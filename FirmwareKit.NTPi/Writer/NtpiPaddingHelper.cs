namespace FirmwareKit.NTPi.Writer;

/// <summary>
/// <para>提供 NTPI 打包过程中的数据填充和随机字节生成工具方法。</para>
/// Provides utility methods for data padding and random byte generation during NTPI packing.
/// </summary>
internal static class NtpiPaddingHelper
{
    private const int AesBlockSize = 16;

    /// <summary>
    /// <para>计算数据填充至 AES 块大小（16 字节）边界后的总大小。</para>
    /// Calculates the total size after padding data to the AES block size (16 bytes) boundary.
    /// </summary>
    /// <param name="dataSize">
    /// <para>原始数据大小（字节）。</para>
    /// Original data size in bytes.
    /// </param>
    /// <returns>
    /// <para>填充后的数据大小，为 16 的倍数。</para>
    /// Padded data size, a multiple of 16.
    /// </returns>
    public static int CalculatePaddedSize(int dataSize)
    {
        int remainder = dataSize % AesBlockSize;
        return remainder == 0 ? dataSize : dataSize + (AesBlockSize - remainder);
    }

    /// <summary>
    /// <para>使用零字节将数据填充至 AES 块大小（16 字节）边界，支持指定有效数据长度。</para>
    /// Pads data to the AES block size (16 bytes) boundary using zero bytes, supporting a specified valid data length.
    /// </summary>
    /// <param name="data">
    /// <para>包含有效数据的缓冲区（可能来自 ArrayPool，长度大于有效数据）。</para>
    /// The buffer containing valid data (may be from ArrayPool with length greater than valid data).
    /// </param>
    /// <param name="validLength">
    /// <para>有效数据的长度。</para>
    /// The length of valid data.
    /// </param>
    /// <returns>
    /// <para>填充后的数据，长度为 16 的倍数。</para>
    /// Padded data with length that is a multiple of 16.
    /// </returns>
    public static byte[] PadToBlockSize(byte[] data, int validLength)
    {
        int remainder = validLength % AesBlockSize;
        if (remainder == 0)
        {
            if (validLength == data.Length)
                return data;

            byte[] result = new byte[validLength];
            Buffer.BlockCopy(data, 0, result, 0, validLength);
            return result;
        }

        int paddedLength = validLength + (AesBlockSize - remainder);

        if (data.Length >= paddedLength)
        {
            Array.Clear(data, validLength, paddedLength - validLength);

            if (paddedLength == data.Length)
                return data;

            byte[] result = new byte[paddedLength];
            Buffer.BlockCopy(data, 0, result, 0, paddedLength);
            return result;
        }

        byte[] padded = new byte[paddedLength];
        Buffer.BlockCopy(data, 0, padded, 0, validLength);
        return padded;
    }

    /// <summary>
    /// <para>生成指定长度的加密安全随机字节数组。</para>
    /// Generates a cryptographically secure random byte array of the specified length.
    /// </summary>
    /// <param name="count">
    /// <para>要生成的字节数。</para>
    /// The number of bytes to generate.
    /// </param>
    /// <returns>
    /// <para>随机字节数组。</para>
    /// The random byte array.
    /// </returns>
    public static byte[] GenerateRandomBytes(int count)
    {
        byte[] bytes = new byte[count];
#if NETCOREAPP2_0_OR_GREATER || NETSTANDARD2_1_OR_GREATER
        RandomNumberGenerator.Fill(bytes);
#else
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
#endif
        return bytes;
    }
}
