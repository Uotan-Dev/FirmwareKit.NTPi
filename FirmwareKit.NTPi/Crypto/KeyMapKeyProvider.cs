namespace FirmwareKit.NTPi.Crypto;

/// <summary>
/// <para>Region6 文件级加密的密钥映射提供者。</para>
/// Key map provider for Region6 file-level encryption.
/// </summary>
/// <remarks>
/// <para>此类根据密钥索引和块索引从 KeyMap 数据中提取 32 字节的 AES 密钥，用于 Region6 数据块的逐块加密解密。</para>
/// This class extracts 32-byte AES keys from KeyMap data based on key index and block index, used for per-block encryption/decryption of Region6 data.
/// </remarks>
public sealed class KeyMapKeyProvider
{
    private readonly byte[] _keyMap;

    /// <summary>
    /// <para>使用指定的 KeyMap 数据初始化 <see cref="KeyMapKeyProvider"/> 类的新实例。</para>
    /// Initializes a new instance of the <see cref="KeyMapKeyProvider"/> class with the specified KeyMap data.
    /// </summary>
    /// <param name="keyMap"><para>KeyMap 的原始字节数据。</para>Raw byte data of the KeyMap.</param>
    /// <exception cref="ArgumentNullException"><para>keyMap 为 null。</para>keyMap is null.</exception>
    /// <exception cref="ArgumentException"><para>keyMap 长度为零。</para>keyMap length is zero.</exception>
    public KeyMapKeyProvider(byte[] keyMap)
    {
        if (keyMap is null)
            throw new ArgumentNullException(nameof(keyMap));

        if (keyMap.Length == 0)
            throw new ArgumentException("KeyMap cannot be empty.", nameof(keyMap));

        _keyMap = keyMap;
    }

    /// <summary>
    /// <para>根据密钥索引和块索引获取对应的 AES-256 密钥。</para>
    /// Gets the AES-256 key corresponding to the specified key index and block index.
    /// </summary>
    /// <param name="keyIndex"><para>密钥索引。</para>The key index.</param>
    /// <param name="blockIdx"><para>块索引。</para>The block index.</param>
    /// <returns><para>从 KeyMap 中提取的 32 字节 AES 密钥。</para>The 32-byte AES key extracted from the KeyMap.</returns>
    /// <remarks>
    /// <para>密钥偏移量计算公式为 (keyIndex + blockIdx) * 32 % keyMap.Length，从 KeyMap 中提取 32 字节作为密钥。</para>
    /// The key offset is calculated as (keyIndex + blockIdx) * 32 % keyMap.Length, extracting 32 bytes from the KeyMap as the key.
    /// </remarks>
    public byte[] GetKey(int keyIndex, int blockIdx)
    {
        int offset = ((keyIndex + blockIdx) * 32) % _keyMap.Length;
        byte[] key = new byte[32];

        if (offset + 32 <= _keyMap.Length)
        {
            Buffer.BlockCopy(_keyMap, offset, key, 0, 32);
        }
        else
        {
            int firstPart = _keyMap.Length - offset;
            Buffer.BlockCopy(_keyMap, offset, key, 0, firstPart);
            Buffer.BlockCopy(_keyMap, 0, key, firstPart, 32 - firstPart);
        }

        return key;
    }

    /// <summary>
    /// <para>根据密钥索引和块索引将 AES-256 密钥写入调用方提供的缓冲区，避免堆分配。</para>
    /// Writes the AES-256 key corresponding to the specified key index and block index into the caller-provided buffer, avoiding heap allocation.
    /// </summary>
    /// <param name="keyIndex"><para>密钥索引。</para>The key index.</param>
    /// <param name="blockIdx"><para>块索引。</para>The block index.</param>
    /// <param name="destination"><para>目标缓冲区，长度至少为 32 字节。</para>The destination buffer, at least 32 bytes in length.</param>
    /// <remarks>
    /// <para>密钥偏移量计算公式为 (keyIndex + blockIdx) * 32 % keyMap.Length，从 KeyMap 中提取 32 字节作为密钥。</para>
    /// The key offset is calculated as (keyIndex + blockIdx) * 32 % keyMap.Length, extracting 32 bytes from the KeyMap as the key.
    /// </remarks>
    public void GetKey(int keyIndex, int blockIdx, byte[] destination)
    {
        if (destination is null)
            throw new ArgumentNullException(nameof(destination));

        if (destination.Length < 32)
            throw new ArgumentException("Destination buffer must be at least 32 bytes.", nameof(destination));

        int offset = ((keyIndex + blockIdx) * 32) % _keyMap.Length;

        if (offset + 32 <= _keyMap.Length)
        {
            Buffer.BlockCopy(_keyMap, offset, destination, 0, 32);
        }
        else
        {
            int firstPart = _keyMap.Length - offset;
            Buffer.BlockCopy(_keyMap, offset, destination, 0, firstPart);
            Buffer.BlockCopy(_keyMap, 0, destination, firstPart, 32 - firstPart);
        }
    }

    /// <summary>
    /// <para>获取 Region6 块加密使用的标准零初始化向量。</para>
    /// Gets the standard zero initialization vector used for Region6 block encryption.
    /// </summary>
    /// <returns><para>16 字节的全零初始化向量的新副本。</para>A new copy of the 16-byte zero initialization vector.</returns>
    /// <remarks>
    /// <para>每次调用返回新的数组副本，防止外部代码修改共享静态数组。</para>
    /// Each call returns a new array copy to prevent external code from modifying the shared static array.
    /// </remarks>
    public static byte[] GetZeroIv() => new byte[16];
}
