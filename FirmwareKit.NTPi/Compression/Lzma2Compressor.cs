using FirmwareKit.NTPi.Exceptions;
using FirmwareKit.NTPi.Helpers;
using FirmwareKit.NTPi.Models;
using SharpCompress.Compressors.LZMA;
using System.Text;

namespace FirmwareKit.NTPi.Compression;

/// <summary>
/// <para>LZMA2 压缩解压服务实现。</para>
/// Implementation of LZMA2 compression and decompression services.
/// </summary>
public sealed class Lzma2Compressor : ILzma2Compressor
{
    /// <summary>
    /// <para>NtDecompressHeader 的大小（字节）。</para>
    /// Size of the NtDecompressHeader in bytes.
    /// </summary>
    private const int HeaderSize = 112;

    /// <summary>
    /// <para>表示使用 LZMA1 压缩的 DecompressSubtype 值。</para>
    /// The DecompressSubtype value indicating LZMA1 compression.
    /// </summary>
    private const uint Lzma1Subtype = 2;

    /// <summary>
    /// <para>缓存的全零 Padding2 字节数组，避免每次压缩调用时分配新的 72 字节数组。</para>
    /// Cached zero-filled Padding2 byte array, avoiding allocation of a new 72-byte array on each compression call.
    /// </summary>
    private static readonly byte[] ZeroPadding2 = new byte[72];

    /// <summary>
    /// <para>缓存的 NTDECOMP Magic 字节数组，避免每次压缩调用时重复编码。</para>
    /// Cached NTDECOMP magic byte array, avoiding repeated encoding on each compression call.
    /// </summary>
    private static readonly byte[] NtDecompMagic = Encoding.ASCII.GetBytes("NTDECOMP");

    /// <summary>
    /// <para>解压 LZMA2 数据。</para>
    /// Decompress LZMA2 data.
    /// </summary>
    /// <param name="data"><para>包含 NtDecompressHeader 的压缩数据。</para>Compressed data including NtDecompressHeader.</param>
    /// <returns><para>解压后的数据。</para>Decompressed data.</returns>
    /// <exception cref="ArgumentNullException"><para>data 为 null。</para>data is null.</exception>
    /// <exception cref="ArgumentException"><para>数据长度不足或头部 Magic 字段无效。</para>Data length is insufficient or header Magic field is invalid.</exception>
    /// <exception cref="Lzma2CompressionException"><para>LZMA2 解压失败，压缩数据可能已损坏。</para>LZMA2 decompression failed, the compressed data may be corrupted.</exception>
    public byte[] Decompress(byte[] data)
    {
        if (data is null)
            throw new ArgumentNullException(nameof(data));

        if (data.Length <= HeaderSize)
            throw new ArgumentException(
                $"Data length ({data.Length}) must be greater than the NtDecompressHeader size ({HeaderSize} bytes).",
                nameof(data));

        var header = ReadAndValidateHeader(data);

        // Use ProcessedSize to determine the actual compressed payload size,
        // as the data may include zero-padding from AES encryption block alignment.
        int payloadSize = (int)header.ProcessedSize;
        if (payloadSize <= 0 || HeaderSize + payloadSize > data.Length)
            payloadSize = data.Length - HeaderSize;

        byte[] result;
        long originalSize = (long)header.OriginalSize;

        if (originalSize > 0 && originalSize <= int.MaxValue)
        {
            result = new byte[originalSize];
            using var preallocatedStream = new MemoryStream(result, 0, (int)originalSize, true);

            try
            {
                if (header.DecompressSubtype == Lzma1Subtype)
                {
                    DecompressLzma1(data, payloadSize, header.OriginalSize, preallocatedStream);
                }
                else
                {
                    DecompressLzma2(data, payloadSize, preallocatedStream);
                }
            }
            catch (Exception ex) when (ex is not ArgumentNullException and not ArgumentException
                                        and not Lzma2CompressionException)
            {
                throw new Lzma2CompressionException(
                    "Failed to decompress LZMA2 data. The compressed data may be corrupted.", ex);
            }

            if (preallocatedStream.Length != originalSize)
            {
                // Use AsSpan().ToArray() to copy only the actual decompressed data
                result = result.AsSpan(0, (int)preallocatedStream.Length).ToArray();
            }
        }
        else
        {
            using var outputStream = new MemoryStream();

            try
            {
                if (header.DecompressSubtype == Lzma1Subtype)
                {
                    DecompressLzma1(data, payloadSize, header.OriginalSize, outputStream);
                }
                else
                {
                    DecompressLzma2(data, payloadSize, outputStream);
                }
            }
            catch (Exception ex) when (ex is not ArgumentNullException and not ArgumentException
                                        and not Lzma2CompressionException)
            {
                throw new Lzma2CompressionException(
                    "Failed to decompress LZMA2 data. The compressed data may be corrupted.", ex);
            }

            result = outputStream.ToArray();
        }

        return result;
    }

    /// <summary>
    /// <para>使用 LZMA2 模式解压数据。</para>
    /// Decompress data using LZMA2 mode.
    /// </summary>
    /// <param name="data"><para>包含 NtDecompressHeader 的完整数据。</para>Full data including NtDecompressHeader.</param>
    /// <param name="payloadSize"><para>压缩载荷的实际大小（不含头部）。</para>Actual size of the compressed payload (excluding header).</param>
    /// <param name="outputStream"><para>解压输出的流。</para>The output stream for decompressed data.</param>
    private static void DecompressLzma2(byte[] data, int payloadSize, MemoryStream outputStream)
    {
        using var inputStream = new MemoryStream(data, HeaderSize, payloadSize);
        using var lzma = LzmaStream.Create(new byte[1], inputStream);
        lzma.CopyTo(outputStream);
    }

    /// <summary>
    /// <para>使用 LZMA1 模式解压数据。</para>
    /// Decompress data using LZMA1 mode.
    /// </summary>
    /// <param name="data"><para>包含 NtDecompressHeader 的完整数据。</para>Full data including NtDecompressHeader.</param>
    /// <param name="payloadSize"><para>压缩载荷的实际大小（不含头部）。</para>Actual size of the compressed payload (excluding header).</param>
    /// <param name="originalSize"><para>原始未压缩数据的大小。</para>The original uncompressed data size.</param>
    /// <param name="outputStream"><para>解压输出的流。</para>The output stream for decompressed data.</param>
    private static void DecompressLzma1(byte[] data, int payloadSize, ulong originalSize, MemoryStream outputStream)
    {
        // LZMA1 payload format: 5 bytes properties + compressed data
        if (payloadSize <= 5)
            throw new Lzma2CompressionException("LZMA1 data is too short to contain valid properties.");

        byte[] properties = new byte[5];
        Array.Copy(data, HeaderSize, properties, 0, 5);

        int compressedDataSize = payloadSize - 5;
        using var inputStream = new MemoryStream(data, HeaderSize + 5, compressedDataSize);
        using var lzma = LzmaStream.Create(properties, inputStream, compressedDataSize, (long)originalSize);
        lzma.CopyTo(outputStream);
    }

    /// <summary>
    /// <para>压缩数据为 LZMA2 格式。</para>
    /// Compress data using LZMA2 format.
    /// </summary>
    /// <param name="data"><para>要压缩的原始数据。</para>Raw data to compress.</param>
    /// <param name="originalSize"><para>原始数据大小。</para>Original data size.</param>
    /// <returns><para>包含 NtDecompressHeader 的压缩数据。</para>Compressed data including NtDecompressHeader.</returns>
    /// <exception cref="ArgumentNullException"><para>data 为 null。</para>data is null.</exception>
    /// <exception cref="ArgumentException"><para>数据为空或大小与 originalSize 不匹配。</para>Data is empty or size does not match originalSize.</exception>
    /// <exception cref="Lzma2CompressionException"><para>LZMA 压缩失败。</para>LZMA compression failed.</exception>
    /// <remarks>
    /// <para>由于 SharpCompress 不支持 LZMA2 编码，此方法使用 LZMA1 进行压缩，并在头部设置 DecompressSubtype = 2 以标识压缩格式。</para>
    /// SharpCompress does not support LZMA2 encoding; this method uses LZMA1 for compression and sets DecompressSubtype = 2 in the header to identify the compression format.
    /// </remarks>
    public byte[] Compress(byte[] data, ulong originalSize)
    {
        if (data is null)
            throw new ArgumentNullException(nameof(data));

        if (data.Length == 0)
            throw new ArgumentException("Data cannot be empty.", nameof(data));

        if ((ulong)data.Length != originalSize)
            throw new ArgumentException(
                $"Data length ({data.Length}) does not match originalSize ({originalSize}).",
                nameof(data));

        byte[] properties;
        int compressedLength;
        byte[] compressedBuffer;
        try
        {
            // Use a MemoryStream with a reasonable initial capacity to reduce resizing
            int estimatedCapacity = Math.Max(256, (int)(originalSize / 2));
            using var compressedStream = new MemoryStream(estimatedCapacity);
            // LZMA2 encoding is not supported in SharpCompress; fall back to LZMA1 compression
            using (var lzma = LzmaStream.Create(LzmaEncoderProperties.Default, false, compressedStream))
            {
                lzma.Write(data, 0, data.Length);
                properties = lzma.Properties;
            }

            compressedLength = (int)compressedStream.Length;
            compressedBuffer = compressedStream.GetBuffer();
        }
        catch (Exception ex) when (ex is not ArgumentNullException and not ArgumentException)
        {
            throw new Lzma2CompressionException("Failed to compress data using LZMA.", ex);
        }

        // Build the full result directly: NtDecompressHeader + 5-byte properties + compressed data
        // This eliminates 2 intermediate array allocations (payload + result copy)
        int payloadLength = 5 + compressedLength;
        byte[] result = new byte[HeaderSize + payloadLength];

        var header = new NtDecompressHeader
        {
            Magic = NtDecompMagic,
            PrimaryType = 1,
            DecompressSubtype = Lzma1Subtype,
            Padding = 0,
            ProcessedSize = (ulong)payloadLength,
            OriginalSize = originalSize,
            Padding2 = ZeroPadding2
        };

        StructHelper.WriteNtDecompressHeader(header, result);

        // Write 5-byte LZMA properties directly into result
        int propLen = Math.Min(properties.Length, 5);
        Buffer.BlockCopy(properties, 0, result, HeaderSize, propLen);

        // Write compressed data directly into result
        Buffer.BlockCopy(compressedBuffer, 0, result, HeaderSize + 5, compressedLength);

        return result;
    }

    /// <summary>
    /// <para>读取并验证 NtDecompressHeader。</para>
    /// Reads and validates the NtDecompressHeader.
    /// </summary>
    /// <param name="data"><para>包含头部的完整数据。</para>Full data including the header.</param>
    /// <returns>
    /// <para>验证通过的 <see cref="NtDecompressHeader"/> 结构体。</para>
    /// The validated <see cref="NtDecompressHeader"/> struct.
    /// </returns>
    /// <exception cref="ArgumentException"><para>头部 Magic 字段不是 "NTDECOMP"。</para>Header Magic field is not "NTDECOMP".</exception>
    private static NtDecompressHeader ReadAndValidateHeader(byte[] data)
    {
        var header = StructHelper.ReadNtDecompressHeader(data);

        if (!header.IsValid())
            throw new ArgumentException(
                $"Invalid NtDecompressHeader Magic: expected 'NTDECOMP', got '{header.GetMagicString()}'.",
                nameof(data));

        return header;
    }
}
