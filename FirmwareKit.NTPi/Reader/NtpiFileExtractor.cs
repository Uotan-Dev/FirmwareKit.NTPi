using FirmwareKit.NTPi.Compression;
using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Exceptions;
using FirmwareKit.NTPi.Helpers;
using FirmwareKit.NTPi.Models;
using System.Buffers;

namespace FirmwareKit.NTPi.Reader;

/// <summary>
/// <para>负责从 NTPI 固件包的 Region6 中提取和解密单个文件。</para>
/// Responsible for extracting and decrypting individual files from Region6 of NTPI firmware packages.
/// </summary>
internal class NtpiFileExtractor
{
    private readonly ICryptoProvider _cryptoProvider;
    private readonly ILzma2Compressor _compressor;

    /// <summary>
    /// <para>使用指定的加密提供者和压缩器初始化 <see cref="NtpiFileExtractor"/> 的新实例。</para>
    /// Initializes a new instance of <see cref="NtpiFileExtractor"/> with the specified crypto provider and compressor.
    /// </summary>
    /// <param name="cryptoProvider">
    /// <para>AES 加密解密服务提供者。</para>
    /// The AES encryption and decryption service provider.
    /// </param>
    /// <param name="compressor">
    /// <para>LZMA2 压缩解压服务提供者。</para>
    /// The LZMA2 compression and decompression service provider.
    /// </param>
    public NtpiFileExtractor(ICryptoProvider cryptoProvider, ILzma2Compressor compressor)
    {
        _cryptoProvider = cryptoProvider ?? throw new ArgumentNullException(nameof(cryptoProvider));
        _compressor = compressor ?? throw new ArgumentNullException(nameof(compressor));
    }

    /// <summary>
    /// <para>从 Region6 数据中提取指定文件条目的原始数据。</para>
    /// Extracts the raw data for the specified file entry from Region6 data.
    /// </summary>
    /// <param name="region6Data">
    /// <para>Region6 的完整数据。</para>
    /// The complete Region6 data.
    /// </param>
    /// <param name="region6Offset">
    /// <para>Region6 数据的起始偏移量。</para>
    /// The starting offset of Region6 data.
    /// </param>
    /// <param name="keyMapProvider">
    /// <para>KeyMap 密钥提供者。</para>
    /// The KeyMap key provider.
    /// </param>
    /// <param name="entry">
    /// <para>要提取的文件条目。</para>
    /// The file entry to extract.
    /// </param>
    /// <returns>
    /// <para>解密并解压后的文件原始数据。</para>
    /// The decrypted and decompressed raw file data.
    /// </returns>
    /// <exception cref="InvalidFormatException">
    /// <para>数据格式无效，如头部不正确或数据超出边界。</para>
    /// The data format is invalid, such as incorrect header or data exceeding boundaries.
    /// </exception>
    public byte[] ExtractFileFromRegion6(byte[] region6Data, int region6Offset, KeyMapKeyProvider keyMapProvider, FileEntry entry)
    {
        long totalDecompressedSize = Math.Max((int)entry.OriginalLength, (int)entry.Length);
        byte[] outputBuffer = ArrayPool<byte>.Shared.Rent((int)totalDecompressedSize);
        try
        {
            int outputOffset = 0;
            long currentOffset = region6Offset + entry.Offset;
            long endOffset = region6Offset + entry.Offset + entry.Length;
            int blockIdx = 0;
            const int ntEncodeHeaderSize = 112;
            byte[] zeroIv = KeyMapKeyProvider.GetZeroIv();

            byte[] blockKeyBuffer = new byte[32];
            while (currentOffset < endOffset)
            {
                if (currentOffset + ntEncodeHeaderSize > region6Data.Length)
                    throw new InvalidFormatException(
                        $"NtEncodeHeader for file '{entry.Name}' at offset {currentOffset} exceeds Region6 boundaries.");

                if (!StructHelper.IsNtEncodeMagic(region6Data, (int)currentOffset))
                    throw new InvalidFormatException(
                        $"Invalid NTENCODE header at offset {currentOffset} in Region6 for file '{entry.Name}'.");

                keyMapProvider.GetKey(entry.KeyIndex, blockIdx, blockKeyBuffer);

                long encryptedSize = (long)StructHelper.ReadNtEncodeOriginalSize(region6Data, (int)currentOffset);
                if (currentOffset + ntEncodeHeaderSize + encryptedSize > region6Data.Length)
                    throw new InvalidFormatException(
                        $"Encrypted data for file '{entry.Name}' at offset {currentOffset} exceeds Region6 boundaries.");

                int encryptedSizeInt = (int)encryptedSize;
                byte[] encryptedData = ArrayPool<byte>.Shared.Rent(encryptedSizeInt);
                try
                {
                    Buffer.BlockCopy(region6Data, (int)currentOffset + ntEncodeHeaderSize, encryptedData, 0, encryptedSizeInt);

                    byte[] dataToDecrypt = encryptedSizeInt == encryptedData.Length
                        ? encryptedData
                        : encryptedData.AsSpan(0, encryptedSizeInt).ToArray();
                    byte[] decrypted = _cryptoProvider.Decrypt(dataToDecrypt, blockKeyBuffer, zeroIv);
                    byte[] decompressed = _compressor.Decompress(decrypted);

                    if (outputOffset + decompressed.Length > outputBuffer.Length)
                    {
                        int newSize = Math.Max(outputBuffer.Length * 2, outputOffset + decompressed.Length);
                        byte[] newBuffer = ArrayPool<byte>.Shared.Rent(newSize);
                        Buffer.BlockCopy(outputBuffer, 0, newBuffer, 0, outputOffset);
                        ArrayPool<byte>.Shared.Return(outputBuffer);
                        outputBuffer = newBuffer;
                    }

                    Buffer.BlockCopy(decompressed, 0, outputBuffer, outputOffset, decompressed.Length);
                    outputOffset += decompressed.Length;
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(encryptedData);
                }

                currentOffset += ntEncodeHeaderSize + encryptedSize;
                blockIdx++;
            }

            byte[] result = new byte[outputOffset];
            Buffer.BlockCopy(outputBuffer, 0, result, 0, outputOffset);
            return result;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(outputBuffer);
        }
    }

    /// <summary>
    /// <para>验证提取的文件数据的 SHA-256 哈希值。</para>
    /// Verifies the SHA-256 hash of extracted file data.
    /// </summary>
    /// <param name="entry">
    /// <para>包含预期哈希值的文件条目。</para>
    /// The file entry containing the expected hash value.
    /// </param>
    /// <param name="data">
    /// <para>要验证的文件数据。</para>
    /// The file data to verify.
    /// </param>
    /// <exception cref="IntegrityVerificationException">
    /// <para>文件哈希验证失败。</para>
    /// File hash verification failed.
    /// </exception>
    public static void VerifyFileHash(FileEntry entry, byte[] data)
    {
        if (string.IsNullOrEmpty(entry.FileSha256Hash))
            return;

        string actualHash = StructHelper.ComputeSha256Hex(data);
        if (!string.Equals(actualHash, entry.FileSha256Hash, StringComparison.OrdinalIgnoreCase))
        {
            throw new IntegrityVerificationException(entry.Name, entry.FileSha256Hash, actualHash);
        }
    }
}
