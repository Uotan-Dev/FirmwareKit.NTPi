namespace FirmwareKit.NTPi.Models;

/// <summary>
/// <para>表示特定版本 NTPI 固件包的加密密钥和初始化向量的不可变记录类。</para>
/// Represents the immutable encryption key and initialization vector for a specific version of the NTPI firmware package.
/// </summary>
/// <remarks>
/// <para>此类在构造时对密钥和初始化向量进行防御性拷贝，确保内部数据不可被外部修改。</para>
/// This class makes defensive copies of the key and IV during construction, ensuring internal data cannot be modified externally.
/// <para><see cref="Key"/> 和 <see cref="Iv"/> 属性返回内部数组的副本，防止调用者篡改原始数据。</para>
/// The <see cref="Key"/> and <see cref="Iv"/> properties return copies of the internal arrays, preventing callers from tampering with the original data.
/// </remarks>
public record NtpiVersionKey
{
    private readonly byte[] _key;
    private readonly byte[] _iv;

    /// <summary>
    /// <para>使用指定的密钥和初始化向量初始化 <see cref="NtpiVersionKey"/> 的新实例。</para>
    /// Initializes a new instance of <see cref="NtpiVersionKey"/> with the specified key and initialization vector.
    /// </summary>
    /// <param name="key">
    /// <para>AES 加密密钥的字节数组。</para>
    /// The byte array of the AES encryption key.
    /// </param>
    /// <param name="iv">
    /// <para>AES 加密初始化向量（IV）的字节数组。</para>
    /// The byte array of the AES encryption initialization vector (IV).
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="key"/> 或 <paramref name="iv"/> 为 null。</para>
    /// <paramref name="key"/> or <paramref name="iv"/> is null.
    /// </exception>
    public NtpiVersionKey(byte[] key, byte[] iv)
    {
        _key = (byte[])(key ?? throw new ArgumentNullException(nameof(key))).Clone();
        _iv = (byte[])(iv ?? throw new ArgumentNullException(nameof(iv))).Clone();
    }

    /// <summary>
    /// <para>获取 AES 加密密钥的副本。</para>
    /// Gets a copy of the AES encryption key.
    /// </summary>
    /// <remarks>
    /// <para>每次访问返回新的数组副本，防止外部代码修改内部密钥数据。</para>
    /// Each access returns a new array copy to prevent external code from modifying the internal key data.
    /// </remarks>
    public byte[] Key => (byte[])_key.Clone();

    /// <summary>
    /// <para>获取 AES 加密初始化向量（IV）的副本。</para>
    /// Gets a copy of the AES encryption initialization vector (IV).
    /// </summary>
    /// <remarks>
    /// <para>每次访问返回新的数组副本，防止外部代码修改内部 IV 数据。</para>
    /// Each access returns a new array copy to prevent external code from modifying the internal IV data.
    /// </remarks>
    public byte[] Iv => (byte[])_iv.Clone();
}
