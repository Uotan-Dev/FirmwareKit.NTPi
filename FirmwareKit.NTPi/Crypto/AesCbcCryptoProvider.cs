namespace FirmwareKit.NTPi.Crypto;

/// <summary>
/// <para>使用 AES-256-CBC 模式提供加密解密服务的实现。</para>
/// Implementation of encryption and decryption services using AES-256-CBC mode.
/// </summary>
/// <remarks>
/// <para>此实现使用 PaddingMode.None，要求解密数据必须是块对齐的（16 字节的倍数）。加密时若数据未对齐，将使用零填充至块大小。</para>
/// This implementation uses PaddingMode.None, requiring decrypted data to be block-aligned (multiple of 16 bytes). If data is not aligned during encryption, it will be zero-padded to the block size.
/// <para>此实现为每次加密/解密操作创建独立的 Aes 实例，避免锁竞争，支持并行调用。</para>
/// This implementation creates a separate Aes instance per encrypt/decrypt operation, avoiding lock contention and supporting parallel invocation.
/// </remarks>
public sealed class AesCbcCryptoProvider : ICryptoProvider
{
    private const int BlockSize = 16;

    /// <summary>
    /// <para>创建预配置的 AES-256-CBC 实例。</para>
    /// Creates a pre-configured AES-256-CBC instance.
    /// </summary>
    private static Aes CreateAes()
    {
        var aes = Aes.Create();
        aes.KeySize = 256;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;
        return aes;
    }

    /// <summary>
    /// <para>使用 AES-256-CBC 模式解密数据。</para>
    /// Decrypt data using AES-256-CBC mode.
    /// </summary>
    /// <param name="data"><para>要解密的密文数据，长度必须是 16 的倍数。</para>Ciphertext data to decrypt, length must be a multiple of 16.</param>
    /// <param name="key"><para>解密密钥（32 字节）。</para>Decryption key (32 bytes).</param>
    /// <param name="iv"><para>初始化向量（16 字节）。</para>Initialization vector (16 bytes).</param>
    /// <returns><para>解密后的明文数据。</para>Decrypted plaintext data.</returns>
    /// <exception cref="ArgumentNullException"><para>data、key 或 iv 为 null。</para>data, key, or iv is null.</exception>
    /// <exception cref="ArgumentException"><para>数据长度不是块大小的倍数，或密钥/IV 长度无效。</para>Data length is not a multiple of the block size, or key/IV length is invalid.</exception>
    public byte[] Decrypt(byte[] data, byte[] key, byte[] iv)
    {
        if (data is null)
            throw new ArgumentNullException(nameof(data));
        if (key is null)
            throw new ArgumentNullException(nameof(key));
        if (iv is null)
            throw new ArgumentNullException(nameof(iv));

        if (data.Length == 0 || data.Length % BlockSize != 0)
            throw new ArgumentException(
                $"Data length ({data.Length}) must be a non-zero multiple of the block size ({BlockSize} bytes).",
                nameof(data));

        using var aes = CreateAes();
        aes.Key = key;
        aes.IV = iv;
        using var decryptor = aes.CreateDecryptor();
        return decryptor.TransformFinalBlock(data, 0, data.Length);
    }

    /// <summary>
    /// <para>使用 AES-256-CBC 模式加密数据。</para>
    /// Encrypt data using AES-256-CBC mode.
    /// </summary>
    /// <param name="data"><para>要加密的明文数据。</para>Plaintext data to encrypt.</param>
    /// <param name="key"><para>加密密钥（32 字节）。</para>Encryption key (32 bytes).</param>
    /// <param name="iv"><para>初始化向量（16 字节）。</para>Initialization vector (16 bytes).</param>
    /// <returns><para>加密后的密文数据。</para>Encrypted ciphertext data.</returns>
    /// <exception cref="ArgumentNullException"><para>data、key 或 iv 为 null。</para>data, key, or iv is null.</exception>
    /// <exception cref="ArgumentException"><para>密钥/IV 长度无效。</para>Key/IV length is invalid.</exception>
    /// <remarks>
    /// <para>若输入数据长度不是块大小（16 字节）的倍数，将使用零字节填充至块大小边界。</para>
    /// If the input data length is not a multiple of the block size (16 bytes), it will be zero-padded to the block size boundary.
    /// </remarks>
    public byte[] Encrypt(byte[] data, byte[] key, byte[] iv)
    {
        if (data is null)
            throw new ArgumentNullException(nameof(data));
        if (key is null)
            throw new ArgumentNullException(nameof(key));
        if (iv is null)
            throw new ArgumentNullException(nameof(iv));

        byte[] paddedData = PadToBlockSize(data);

        using var aes = CreateAes();
        aes.Key = key;
        aes.IV = iv;
        using var encryptor = aes.CreateEncryptor();
        return encryptor.TransformFinalBlock(paddedData, 0, paddedData.Length);
    }

    /// <summary>
    /// <para>计算数据填充至 AES 块大小边界后的总大小。</para>
    /// Calculates the total size after padding data to the AES block size boundary.
    /// </summary>
    /// <param name="dataLength"><para>原始数据长度。</para>Original data length.</param>
    /// <returns><para>填充后的数据大小，为 16 的倍数。</para>Padded data size, a multiple of 16.</returns>
    public static int CalculatePaddedLength(int dataLength)
    {
        int remainder = dataLength % BlockSize;
        return remainder == 0 ? dataLength : dataLength + (BlockSize - remainder);
    }

    /// <summary>
    /// <para>使用零字节将数据填充至 AES 块大小边界。</para>
    /// Pads data to the AES block size boundary using zero bytes.
    /// </summary>
    /// <param name="data"><para>要填充的原始数据。</para>Original data to pad.</param>
    /// <returns><para>填充后的数据，长度为 16 的倍数。</para>Padded data with length that is a multiple of 16.</returns>
    private static byte[] PadToBlockSize(byte[] data)
    {
        int remainder = data.Length % BlockSize;
        if (remainder == 0)
            return data;

        int paddedLength = data.Length + (BlockSize - remainder);
        byte[] padded = new byte[paddedLength];
        Array.Copy(data, padded, data.Length);
        return padded;
    }
}
