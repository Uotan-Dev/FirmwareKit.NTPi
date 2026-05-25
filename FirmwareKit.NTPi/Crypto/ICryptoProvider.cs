namespace FirmwareKit.NTPi.Crypto;

/// <summary>
/// <para>AES 加密解密服务接口。</para>
/// Interface for AES encryption and decryption services.
/// </summary>
public interface ICryptoProvider
{
    /// <summary>
    /// <para>使用 AES-256-CBC 模式解密数据。</para>
    /// Decrypt data using AES-256-CBC mode.
    /// </summary>
    /// <param name="data"><para>要解密的密文数据。</para>Ciphertext data to decrypt.</param>
    /// <param name="key"><para>解密密钥。</para>Decryption key.</param>
    /// <param name="iv"><para>初始化向量。</para>Initialization vector.</param>
    /// <returns><para>解密后的明文数据。</para>Decrypted plaintext data.</returns>
    byte[] Decrypt(byte[] data, byte[] key, byte[] iv);

    /// <summary>
    /// <para>使用 AES-256-CBC 模式加密数据。</para>
    /// Encrypt data using AES-256-CBC mode.
    /// </summary>
    /// <param name="data"><para>要加密的明文数据。</para>Plaintext data to encrypt.</param>
    /// <param name="key"><para>加密密钥。</para>Encryption key.</param>
    /// <param name="iv"><para>初始化向量。</para>Initialization vector.</param>
    /// <returns><para>加密后的密文数据。</para>Encrypted ciphertext data.</returns>
    byte[] Encrypt(byte[] data, byte[] key, byte[] iv);
}
