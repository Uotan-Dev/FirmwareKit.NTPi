namespace FirmwareKit.NTPi.Compression;

/// <summary>
/// <para>LZMA2 压缩解压服务接口。</para>
/// Interface for LZMA2 compression and decompression services.
/// </summary>
public interface ILzma2Compressor
{
    /// <summary>
    /// <para>解压 LZMA2 数据。</para>
    /// Decompress LZMA2 data.
    /// </summary>
    /// <param name="data"><para>包含 NtDecompressHeader 的压缩数据。</para>Compressed data including NtDecompressHeader.</param>
    /// <returns><para>解压后的数据。</para>Decompressed data.</returns>
    byte[] Decompress(byte[] data);

    /// <summary>
    /// <para>压缩数据为 LZMA2 格式。</para>
    /// Compress data using LZMA2 format.
    /// </summary>
    /// <param name="data"><para>要压缩的原始数据。</para>Raw data to compress.</param>
    /// <param name="originalSize"><para>原始数据大小。</para>Original data size.</param>
    /// <returns><para>包含 NtDecompressHeader 的压缩数据。</para>Compressed data including NtDecompressHeader.</returns>
    byte[] Compress(byte[] data, ulong originalSize);
}
