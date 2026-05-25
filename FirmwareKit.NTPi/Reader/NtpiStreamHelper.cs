using FirmwareKit.NTPi.Exceptions;
using System.Buffers;

namespace FirmwareKit.NTPi.Reader;

/// <summary>
/// <para>提供 NTPI 读取过程中的流和缓冲区操作工具方法。</para>
/// Provides utility methods for stream and buffer operations during NTPI reading.
/// </summary>
internal static class NtpiStreamHelper
{
    /// <summary>
    /// <para>使用 ArrayPool 从流中读取全部数据，减少大数组分配的 GC 压力。</para>
    /// Reads all data from a stream using ArrayPool, reducing GC pressure from large array allocations.
    /// </summary>
    /// <param name="stream">
    /// <para>要读取的流。</para>
    /// The stream to read from.
    /// </param>
    /// <returns>
    /// <para>包含租用缓冲区和有效数据长度的元组。</para>
    /// A tuple containing the rented buffer and the valid data length.
    /// </returns>
    public static (byte[] Buffer, int Length) ReadStreamToPool(Stream stream)
    {
        long length = stream.Length - stream.Position;
        if (length > int.MaxValue)
            throw new InvalidFormatException("File is too large to process.");

        int intLength = (int)length;
        byte[] rented = ArrayPool<byte>.Shared.Rent(intLength);
        int totalRead = 0;
        int bytesRemaining = intLength;

        while (bytesRemaining > 0)
        {
            int bytesRead = stream.Read(rented, totalRead, bytesRemaining);
            if (bytesRead == 0)
                break;

            totalRead += bytesRead;
            bytesRemaining -= bytesRead;
        }

        return (rented, totalRead);
    }

    /// <summary>
    /// <para>异步使用 ArrayPool 从流中读取全部数据。</para>
    /// Asynchronously reads all data from a stream using ArrayPool.
    /// </summary>
    /// <param name="stream">
    /// <para>要读取的流。</para>
    /// The stream to read from.
    /// </param>
    /// <param name="cancellationToken">
    /// <para>取消令牌。</para>
    /// The cancellation token.
    /// </param>
    /// <returns>
    /// <para>包含租用缓冲区和有效数据长度的元组。</para>
    /// A tuple containing the rented buffer and the valid data length.
    /// </returns>
    public static async Task<(byte[] Buffer, int Length)> ReadStreamToPoolAsync(Stream stream, CancellationToken cancellationToken)
    {
        long length = stream.Length - stream.Position;
        if (length > int.MaxValue)
            throw new InvalidFormatException("File is too large to process.");

        int intLength = (int)length;
        byte[] rented = ArrayPool<byte>.Shared.Rent(intLength);
        int totalRead = 0;
        int bytesRemaining = intLength;

        while (bytesRemaining > 0)
        {
            int bytesRead = await stream.ReadAsync(rented, totalRead, bytesRemaining, cancellationToken).ConfigureAwait(false);
            if (bytesRead == 0)
                break;

            totalRead += bytesRead;
            bytesRemaining -= bytesRead;
        }

        return (rented, totalRead);
    }

    /// <summary>
    /// <para>将 ArrayPool 租用的缓冲区归还到池中。</para>
    /// Returns a rented ArrayPool buffer to the pool.
    /// </summary>
    /// <param name="buffer">
    /// <para>要归还的缓冲区。</para>
    /// The buffer to return.
    /// </param>
    public static void ReturnPooledBuffer(byte[] buffer)
    {
        ArrayPool<byte>.Shared.Return(buffer);
    }

    /// <summary>
    /// <para>从流中精确读取指定数量的字节。</para>
    /// Reads exactly the specified number of bytes from the stream.
    /// </summary>
    /// <param name="stream">
    /// <para>要读取的流。</para>
    /// The stream to read from.
    /// </param>
    /// <param name="buffer">
    /// <para>存储读取数据的缓冲区。</para>
    /// The buffer to store the read data.
    /// </param>
    /// <param name="offset">
    /// <para>缓冲区中的起始偏移量。</para>
    /// The starting offset in the buffer.
    /// </param>
    /// <param name="count">
    /// <para>要读取的字节数。</para>
    /// The number of bytes to read.
    /// </param>
    /// <exception cref="InvalidFormatException">
    /// <para>流在读取完指定字节数之前结束。</para>
    /// The stream ended before the specified number of bytes could be read.
    /// </exception>
    public static void ReadExact(Stream stream, byte[] buffer, int offset, int count)
    {
        int totalRead = 0;
        while (totalRead < count)
        {
            int bytesRead = stream.Read(buffer, offset + totalRead, count - totalRead);
            if (bytesRead == 0)
                throw new InvalidFormatException($"Unexpected end of stream: expected {count} bytes, got {totalRead}.");
            totalRead += bytesRead;
        }
    }

    /// <summary>
    /// <para>异步从流中精确读取指定数量的字节。</para>
    /// Asynchronously reads exactly the specified number of bytes from the stream.
    /// </summary>
    /// <param name="stream">
    /// <para>要读取的流。</para>
    /// The stream to read from.
    /// </param>
    /// <param name="buffer">
    /// <para>存储读取数据的缓冲区。</para>
    /// The buffer to store the read data.
    /// </param>
    /// <param name="offset">
    /// <para>缓冲区中的起始偏移量。</para>
    /// The starting offset in the buffer.
    /// </param>
    /// <param name="count">
    /// <para>要读取的字节数。</para>
    /// The number of bytes to read.
    /// </param>
    /// <param name="cancellationToken">
    /// <para>取消令牌。</para>
    /// The cancellation token.
    /// </param>
    /// <exception cref="InvalidFormatException">
    /// <para>流在读取完指定字节数之前结束。</para>
    /// The stream ended before the specified number of bytes could be read.
    /// </exception>
    public static async Task ReadExactAsync(Stream stream, byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        int totalRead = 0;
        while (totalRead < count)
        {
            int bytesRead = await stream.ReadAsync(buffer, offset + totalRead, count - totalRead, cancellationToken).ConfigureAwait(false);
            if (bytesRead == 0)
                throw new InvalidFormatException($"Unexpected end of stream: expected {count} bytes, got {totalRead}.");
            totalRead += bytesRead;
        }
    }

    /// <summary>
    /// <para>异步将字节数据写入文件。</para>
    /// Asynchronously writes byte data to a file.
    /// </summary>
    /// <param name="path">
    /// <para>文件路径。</para>
    /// The file path.
    /// </param>
    /// <param name="data">
    /// <para>要写入的数据。</para>
    /// The data to write.
    /// </param>
    /// <param name="cancellationToken">
    /// <para>取消令牌。</para>
    /// The cancellation token.
    /// </param>
    public static async Task WriteFileAsync(string path, byte[] data, CancellationToken cancellationToken)
    {
        const int defaultBufferSize = 81920;
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, defaultBufferSize, FileOptions.Asynchronous);
        await stream.WriteAsync(data, 0, data.Length, cancellationToken).ConfigureAwait(false);
    }
}
