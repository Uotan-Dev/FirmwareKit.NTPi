using FirmwareKit.NTPi.Models;

namespace FirmwareKit.NTPi.Crypto;

/// <summary>
/// <para>密钥提供者接口。</para>
/// Interface for key providers.
/// </summary>
public interface IKeyProvider
{
    /// <summary>
    /// <para>获取指定区域的加密密钥和初始化向量。</para>
    /// Get the encryption key and initialization vector for the specified region.
    /// </summary>
    /// <param name="regionType"><para>区域类型。</para>Region type.</param>
    /// <returns><para>密钥和初始化向量，如果未找到则返回 null。</para>Key and IV, or null if not found.</returns>
    (byte[] Key, byte[] Iv)? GetKey(RegionType regionType);
}
