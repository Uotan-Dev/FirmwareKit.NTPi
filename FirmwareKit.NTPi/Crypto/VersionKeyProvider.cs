using FirmwareKit.NTPi.Exceptions;
using FirmwareKit.NTPi.Models;

namespace FirmwareKit.NTPi.Crypto;

/// <summary>
/// <para>基于 NTPI 固件版本号的密钥提供者实现。</para>
/// Key provider implementation based on NTPI firmware version numbers.
/// </summary>
/// <remarks>
/// <para>此实现通过 <see cref="NtpiVersionRegistry"/> 查询指定版本对应的区域加密密钥。</para>
/// This implementation queries region encryption keys for the specified version through <see cref="NtpiVersionRegistry"/>.
/// </remarks>
public sealed class VersionKeyProvider : IKeyProvider
{
    private readonly Dictionary<int, NtpiVersionKey> _versionKeys;

    /// <summary>
    /// <para>使用指定的版本号初始化 <see cref="VersionKeyProvider"/> 类的新实例。</para>
    /// Initializes a new instance of the <see cref="VersionKeyProvider"/> class with the specified version numbers.
    /// </summary>
    /// <param name="major"><para>主版本号。</para>The major version number.</param>
    /// <param name="minor"><para>次版本号。</para>The minor version number.</param>
    /// <param name="patch"><para>修订版本号。</para>The patch version number.</param>
    /// <exception cref="UnsupportedVersionException"><para>指定版本未在注册表中找到对应的密钥。</para>No keys found in the registry for the specified version.</exception>
    public VersionKeyProvider(ulong major, ulong minor, ulong patch)
    {
        var keys = NtpiVersionRegistry.GetKeysForVersion(major, minor, patch)
            ?? throw new UnsupportedVersionException(major, minor, patch);

        _versionKeys = keys;
    }

    /// <summary>
    /// <para>获取指定区域的加密密钥和初始化向量。</para>
    /// Get the encryption key and initialization vector for the specified region.
    /// </summary>
    /// <param name="regionType"><para>区域类型。</para>Region type.</param>
    /// <returns><para>密钥和初始化向量，如果未找到则返回 null。</para>Key and IV, or null if not found.</returns>
    public (byte[] Key, byte[] Iv)? GetKey(RegionType regionType)
    {
        if (_versionKeys.TryGetValue((int)regionType, out var versionKey))
            return (versionKey.Key, versionKey.Iv);

        return null;
    }
}
