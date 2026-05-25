using FirmwareKit.NTPi.Models;
using System.Buffers.Binary;

namespace FirmwareKit.NTPi.Helpers;

/// <summary>
/// <para>提供基于 Span 的高性能结构体读写操作，替代 Marshal.PtrToStructure 以减少内存分配和避免反射开销。</para>
/// Provides Span-based high-performance struct read/write operations, replacing Marshal.PtrToStructure to reduce memory allocations and avoid reflection overhead.
/// </summary>
internal static class StructHelper
{
    /// <summary>
    /// <para>从只读字节跨度中读取 NtpiHeader 结构体。</para>
    /// Reads an NtpiHeader struct from a read-only byte span.
    /// </summary>
    /// <param name="data">
    /// <para>包含头部数据的字节跨度，长度至少为 48 字节。</para>
    /// The byte span containing the header data, at least 48 bytes in length.
    /// </param>
    /// <returns>
    /// <para>读取到的 <see cref="NtpiHeader"/> 结构体。</para>
    /// The read <see cref="NtpiHeader"/> struct.
    /// </returns>
    public static NtpiHeader ReadNtpiHeader(ReadOnlySpan<byte> data)
    {
        var header = new NtpiHeader
        {
            Magic = data.Slice(0, 4).ToArray(),
            Padding = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4)),
            VersionMajor = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(8)),
            VersionMinor = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(16)),
            VersionPatch = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(24)),
            FirstRegionHeader = ReadRegionHeader(data.Slice(32))
        };
        return header;
    }

    /// <summary>
    /// <para>从只读字节跨度中读取 RegionHeader 结构体。</para>
    /// Reads a RegionHeader struct from a read-only byte span.
    /// </summary>
    /// <param name="data">
    /// <para>包含头部数据的字节跨度，长度至少为 16 字节。</para>
    /// The byte span containing the header data, at least 16 bytes in length.
    /// </param>
    /// <returns>
    /// <para>读取到的 <see cref="RegionHeader"/> 结构体。</para>
    /// The read <see cref="RegionHeader"/> struct.
    /// </returns>
    public static RegionHeader ReadRegionHeader(ReadOnlySpan<byte> data)
    {
        return new RegionHeader
        {
            RegionType = BinaryPrimitives.ReadUInt64LittleEndian(data),
            RegionSize = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(8))
        };
    }

    /// <summary>
    /// <para>从只读字节跨度中读取 RegionBlockHeader 结构体。</para>
    /// Reads a RegionBlockHeader struct from a read-only byte span.
    /// </summary>
    /// <param name="data">
    /// <para>包含头部数据的字节跨度，长度至少为 40 字节。</para>
    /// The byte span containing the header data, at least 40 bytes in length.
    /// </param>
    /// <returns>
    /// <para>读取到的 <see cref="RegionBlockHeader"/> 结构体。</para>
    /// The read <see cref="RegionBlockHeader"/> struct.
    /// </returns>
    public static RegionBlockHeader ReadRegionBlockHeader(ReadOnlySpan<byte> data)
    {
        return new RegionBlockHeader
        {
            ThisHeader = ReadRegionHeader(data),
            NextHeader = ReadRegionHeader(data.Slice(16)),
            RealSize = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(32))
        };
    }

    /// <summary>
    /// <para>从只读字节跨度中读取 NtEncodeHeader 结构体。</para>
    /// Reads an NtEncodeHeader struct from a read-only byte span.
    /// </summary>
    /// <param name="data">
    /// <para>包含头部数据的字节跨度，长度至少为 112 字节。</para>
    /// The byte span containing the header data, at least 112 bytes in length.
    /// </param>
    /// <returns>
    /// <para>读取到的 <see cref="NtEncodeHeader"/> 结构体。</para>
    /// The read <see cref="NtEncodeHeader"/> struct.
    /// </returns>
    public static NtEncodeHeader ReadNtEncodeHeader(ReadOnlySpan<byte> data)
    {
        var header = new NtEncodeHeader
        {
            Magic = data.Slice(0, 8).ToArray(),
            PrimaryType = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(8)),
            CompressSubtype = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(12)),
            EncryptSubtype = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(16)),
            Padding = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(20)),
            ProcessedSize = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(24)),
            OriginalSize = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(32)),
            Key = data.Slice(40, 32).ToArray(),
            Iv = data.Slice(72, 32).ToArray(),
            KeySize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(104)),
            IvSize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(108))
        };
        return header;
    }

    /// <summary>
    /// <para>验证 NtEncodeHeader 的 Magic 字段是否为 "NTENCODE"。</para>
    /// Validates whether the Magic field of NtEncodeHeader is "NTENCODE".
    /// <para>使用 Span 直接比较，避免分配 Magic 字节数组和创建不完整结构体。</para>
    /// Uses Span direct comparison, avoiding allocation of Magic byte array and creation of incomplete struct.
    /// </summary>
    /// <param name="data">
    /// <para>包含头部数据的字节跨度，长度至少为 8 字节。</para>
    /// The byte span containing the header data, at least 8 bytes in length.
    /// </param>
    /// <returns>
    /// <para>如果 Magic 为 "NTENCODE" 则返回 true。</para>
    /// Returns true if Magic is "NTENCODE".
    /// </returns>
    public static bool IsNtEncodeMagic(ReadOnlySpan<byte> data)
    {
        return data.Length >= 8
            && data[0] == (byte)'N'
            && data[1] == (byte)'T'
            && data[2] == (byte)'E'
            && data[3] == (byte)'N'
            && data[4] == (byte)'C'
            && data[5] == (byte)'O'
            && data[6] == (byte)'D'
            && data[7] == (byte)'E';
    }

    /// <summary>
    /// <para>从只读字节跨度中读取 NtEncodeHeader 的 OriginalSize 字段，跳过完整结构体创建。</para>
    /// Reads the OriginalSize field of NtEncodeHeader from a read-only byte span, skipping full struct creation.
    /// </summary>
    /// <param name="data">
    /// <para>包含头部数据的字节跨度，长度至少为 40 字节。</para>
    /// The byte span containing the header data, at least 40 bytes in length.
    /// </param>
    /// <returns>
    /// <para>OriginalSize 字段的值。</para>
    /// The value of the OriginalSize field.
    /// </returns>
    public static ulong ReadNtEncodeOriginalSize(ReadOnlySpan<byte> data)
    {
        return BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(32));
    }

    /// <summary>
    /// <para>从只读字节跨度中读取 NtDecompressHeader 结构体。</para>
    /// Reads an NtDecompressHeader struct from a read-only byte span.
    /// </summary>
    /// <param name="data">
    /// <para>包含头部数据的字节跨度，长度至少为 112 字节。</para>
    /// The byte span containing the header data, at least 112 bytes in length.
    /// </param>
    /// <returns>
    /// <para>读取到的 <see cref="NtDecompressHeader"/> 结构体。</para>
    /// The read <see cref="NtDecompressHeader"/> struct.
    /// </returns>
    public static NtDecompressHeader ReadNtDecompressHeader(ReadOnlySpan<byte> data)
    {
        var header = new NtDecompressHeader
        {
            Magic = data.Slice(0, 8).ToArray(),
            PrimaryType = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(8)),
            DecompressSubtype = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(12)),
            Padding = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(16)),
            ProcessedSize = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(24)),
            OriginalSize = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(32)),
            Padding2 = data.Slice(40, 72).ToArray()
        };
        return header;
    }

    /// <summary>
    /// <para>将 NtpiHeader 结构体写入字节跨度。</para>
    /// Writes an NtpiHeader struct to a byte span.
    /// </summary>
    /// <param name="header">
    /// <para>要写入的头部结构体。</para>
    /// The header struct to write.
    /// </param>
    /// <param name="destination">
    /// <para>目标字节跨度，长度至少为 48 字节。</para>
    /// The destination byte span, at least 48 bytes in length.
    /// </param>
    public static void WriteNtpiHeader(NtpiHeader header, Span<byte> destination)
    {
        header.Magic.AsSpan().CopyTo(destination);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(4), header.Padding);
        BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(8), header.VersionMajor);
        BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(16), header.VersionMinor);
        BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(24), header.VersionPatch);
        WriteRegionHeader(header.FirstRegionHeader, destination.Slice(32));
    }

    /// <summary>
    /// <para>将 RegionHeader 结构体写入字节跨度。</para>
    /// Writes a RegionHeader struct to a byte span.
    /// </summary>
    /// <param name="header">
    /// <para>要写入的头部结构体。</para>
    /// The header struct to write.
    /// </param>
    /// <param name="destination">
    /// <para>目标字节跨度，长度至少为 16 字节。</para>
    /// The destination byte span, at least 16 bytes in length.
    /// </param>
    public static void WriteRegionHeader(RegionHeader header, Span<byte> destination)
    {
        BinaryPrimitives.WriteUInt64LittleEndian(destination, header.RegionType);
        BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(8), header.RegionSize);
    }

    /// <summary>
    /// <para>将 RegionBlockHeader 结构体写入字节跨度。</para>
    /// Writes a RegionBlockHeader struct to a byte span.
    /// </summary>
    /// <param name="header">
    /// <para>要写入的头部结构体。</para>
    /// The header struct to write.
    /// </param>
    /// <param name="destination">
    /// <para>目标字节跨度，长度至少为 40 字节。</para>
    /// The destination byte span, at least 40 bytes in length.
    /// </param>
    public static void WriteRegionBlockHeader(RegionBlockHeader header, Span<byte> destination)
    {
        WriteRegionHeader(header.ThisHeader, destination);
        WriteRegionHeader(header.NextHeader, destination.Slice(16));
        BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(32), header.RealSize);
    }

    /// <summary>
    /// <para>将 NtEncodeHeader 结构体写入字节跨度。</para>
    /// Writes an NtEncodeHeader struct to a byte span.
    /// </summary>
    /// <param name="header">
    /// <para>要写入的头部结构体。</para>
    /// The header struct to write.
    /// </param>
    /// <param name="destination">
    /// <para>目标字节跨度，长度至少为 112 字节。</para>
    /// The destination byte span, at least 112 bytes in length.
    /// </param>
    public static void WriteNtEncodeHeader(NtEncodeHeader header, Span<byte> destination)
    {
        header.Magic.AsSpan().CopyTo(destination);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(8), header.PrimaryType);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(12), header.CompressSubtype);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(16), header.EncryptSubtype);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(20), header.Padding);
        BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(24), header.ProcessedSize);
        BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(32), header.OriginalSize);
        header.Key.AsSpan().CopyTo(destination.Slice(40));
        header.Iv.AsSpan().CopyTo(destination.Slice(72));
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(104), header.KeySize);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(108), header.IvSize);
    }

    /// <summary>
    /// <para>将 NtDecompressHeader 结构体写入字节跨度。</para>
    /// Writes an NtDecompressHeader struct to a byte span.
    /// </summary>
    /// <param name="header">
    /// <para>要写入的头部结构体。</para>
    /// The header struct to write.
    /// </param>
    /// <param name="destination">
    /// <para>目标字节跨度，长度至少为 112 字节。</para>
    /// The destination byte span, at least 112 bytes in length.
    /// </param>
    public static void WriteNtDecompressHeader(NtDecompressHeader header, Span<byte> destination)
    {
        header.Magic.AsSpan().CopyTo(destination);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(8), header.PrimaryType);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(12), header.DecompressSubtype);
        BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(16), header.Padding);
        BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(24), header.ProcessedSize);
        BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(32), header.OriginalSize);
        header.Padding2.AsSpan().CopyTo(destination.Slice(40));
    }

    /// <summary>
    /// <para>从字节数组的指定偏移量处读取 NtpiHeader 结构体。</para>
    /// Reads an NtpiHeader struct from a byte array at the specified offset.
    /// </summary>
    /// <param name="data">
    /// <para>包含头部数据的字节数组。</para>
    /// The byte array containing the header data.
    /// </param>
    /// <param name="offset">
    /// <para>起始偏移量，默认为 0。</para>
    /// The starting offset, default is 0.
    /// </param>
    /// <returns>
    /// <para>读取到的 <see cref="NtpiHeader"/> 结构体。</para>
    /// The read <see cref="NtpiHeader"/> struct.
    /// </returns>
    public static NtpiHeader ReadNtpiHeader(byte[] data, int offset = 0)
    {
        return ReadNtpiHeader(data.AsSpan(offset));
    }

    /// <summary>
    /// <para>从字节数组的指定偏移量处读取 RegionHeader 结构体。</para>
    /// Reads a RegionHeader struct from a byte array at the specified offset.
    /// </summary>
    public static RegionHeader ReadRegionHeader(byte[] data, int offset = 0)
    {
        return ReadRegionHeader(data.AsSpan(offset));
    }

    /// <summary>
    /// <para>从字节数组的指定偏移量处读取 RegionBlockHeader 结构体。</para>
    /// Reads a RegionBlockHeader struct from a byte array at the specified offset.
    /// </summary>
    public static RegionBlockHeader ReadRegionBlockHeader(byte[] data, int offset = 0)
    {
        return ReadRegionBlockHeader(data.AsSpan(offset));
    }

    /// <summary>
    /// <para>从字节数组的指定偏移量处读取 NtEncodeHeader 结构体。</para>
    /// Reads an NtEncodeHeader struct from a byte array at the specified offset.
    /// </summary>
    public static NtEncodeHeader ReadNtEncodeHeader(byte[] data, int offset = 0)
    {
        return ReadNtEncodeHeader(data.AsSpan(offset));
    }

    /// <summary>
    /// <para>验证字节数组指定偏移量处的 NtEncodeHeader Magic 字段。</para>
    /// Validates the NtEncodeHeader Magic field at the specified offset in a byte array.
    /// </summary>
    public static bool IsNtEncodeMagic(byte[] data, int offset = 0)
    {
        return IsNtEncodeMagic(data.AsSpan(offset));
    }

    /// <summary>
    /// <para>从字节数组指定偏移量处读取 NtEncodeHeader 的 OriginalSize 字段。</para>
    /// Reads the OriginalSize field of NtEncodeHeader from a byte array at the specified offset.
    /// </summary>
    public static ulong ReadNtEncodeOriginalSize(byte[] data, int offset = 0)
    {
        return ReadNtEncodeOriginalSize(data.AsSpan(offset));
    }

    /// <summary>
    /// <para>从字节数组的指定偏移量处读取 NtDecompressHeader 结构体。</para>
    /// Reads an NtDecompressHeader struct from a byte array at the specified offset.
    /// </summary>
    public static NtDecompressHeader ReadNtDecompressHeader(byte[] data, int offset = 0)
    {
        return ReadNtDecompressHeader(data.AsSpan(offset));
    }

    /// <summary>
    /// <para>将 NtpiHeader 结构体写入字节数组的指定偏移量处。</para>
    /// Writes an NtpiHeader struct to a byte array at the specified offset.
    /// </summary>
    public static void WriteNtpiHeader(NtpiHeader header, byte[] destination, int offset = 0)
    {
        WriteNtpiHeader(header, destination.AsSpan(offset));
    }

    /// <summary>
    /// <para>将 RegionHeader 结构体写入字节数组的指定偏移量处。</para>
    /// Writes a RegionHeader struct to a byte array at the specified offset.
    /// </summary>
    public static void WriteRegionHeader(RegionHeader header, byte[] destination, int offset = 0)
    {
        WriteRegionHeader(header, destination.AsSpan(offset));
    }

    /// <summary>
    /// <para>将 RegionBlockHeader 结构体写入字节数组的指定偏移量处。</para>
    /// Writes a RegionBlockHeader struct to a byte array at the specified offset.
    /// </summary>
    public static void WriteRegionBlockHeader(RegionBlockHeader header, byte[] destination, int offset = 0)
    {
        WriteRegionBlockHeader(header, destination.AsSpan(offset));
    }

    /// <summary>
    /// <para>将 NtEncodeHeader 结构体写入字节数组的指定偏移量处。</para>
    /// Writes an NtEncodeHeader struct to a byte array at the specified offset.
    /// </summary>
    public static void WriteNtEncodeHeader(NtEncodeHeader header, byte[] destination, int offset = 0)
    {
        WriteNtEncodeHeader(header, destination.AsSpan(offset));
    }

    /// <summary>
    /// <para>将 NtDecompressHeader 结构体写入字节数组的指定偏移量处。</para>
    /// Writes an NtDecompressHeader struct to a byte array at the specified offset.
    /// </summary>
    public static void WriteNtDecompressHeader(NtDecompressHeader header, byte[] destination, int offset = 0)
    {
        WriteNtDecompressHeader(header, destination.AsSpan(offset));
    }

    /// <summary>
    /// <para>计算 SHA-256 哈希并返回小写十六进制字符串，使用栈分配减少堆分配。</para>
    /// Computes the SHA-256 hash and returns a lowercase hexadecimal string, using stack allocation to reduce heap allocations.
    /// </summary>
    /// <param name="data">
    /// <para>要计算哈希的数据。</para>
    /// The data to hash.
    /// </param>
    /// <returns>
    /// <para>SHA-256 哈希的小写十六进制字符串。</para>
    /// The lowercase hexadecimal string of the SHA-256 hash.
    /// </returns>
    public static string ComputeSha256Hex(byte[] data)
    {
        if (data is null)
            throw new ArgumentNullException(nameof(data));

        Span<byte> hash = stackalloc byte[32];
#if NET6_0_OR_GREATER
        SHA256.HashData(data, hash);
#else
        using var sha256 = SHA256.Create();
        byte[] hashArray = sha256.ComputeHash(data);
        hashArray.AsSpan().CopyTo(hash);
#endif
        return ConvertToHexString(hash);
    }

    /// <summary>
    /// <para>计算 SHA-256 哈希并返回小写十六进制字符串，使用栈分配减少堆分配。</para>
    /// Computes the SHA-256 hash and returns a lowercase hexadecimal string, using stack allocation to reduce heap allocations.
    /// </summary>
    /// <param name="data">
    /// <para>要计算哈希的数据。</para>
    /// The data to hash.
    /// </param>
    /// <returns>
    /// <para>SHA-256 哈希的小写十六进制字符串。</para>
    /// The lowercase hexadecimal string of the SHA-256 hash.
    /// </returns>
    public static string ComputeSha256Hex(ReadOnlySpan<byte> data)
    {
        Span<byte> hash = stackalloc byte[32];
#if NET6_0_OR_GREATER
        SHA256.HashData(data, hash);
#else
        using var sha256 = SHA256.Create();
        byte[] hashArray = sha256.ComputeHash(data.ToArray());
        hashArray.AsSpan().CopyTo(hash);
#endif
        return ConvertToHexString(hash);
    }

    /// <summary>
    /// <para>将字节跨度转换为小写十六进制字符串，避免使用 BitConverter.ToString 和 Replace 产生的中间字符串分配。</para>
    /// Converts a byte span to a lowercase hexadecimal string, avoiding intermediate string allocations from BitConverter.ToString and Replace.
    /// </summary>
    /// <param name="bytes">
    /// <para>要转换的字节跨度。</para>
    /// The byte span to convert.
    /// </param>
    /// <returns>
    /// <para>小写十六进制字符串。</para>
    /// The lowercase hexadecimal string.
    /// </returns>
    private static string ConvertToHexString(ReadOnlySpan<byte> bytes)
    {
#if NET6_0_OR_GREATER
        return Convert.ToHexString(bytes).ToLowerInvariant();
#else
        const string hexChars = "0123456789abcdef";
        char[] chars = new char[bytes.Length * 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            chars[i * 2] = hexChars[bytes[i] >> 4];
            chars[i * 2 + 1] = hexChars[bytes[i] & 0x0F];
        }
        return new string(chars);
#endif
    }
}
