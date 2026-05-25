namespace FirmwareKit.NTPi.Models;

/// <summary>
/// <para>提供 NTPI 固件包版本密钥注册和查询功能的静态类。</para>
/// Provides static methods for registering and querying NTPI firmware package version keys.
/// </summary>
/// <remarks>
/// <para>该类维护一个版本到密钥映射的注册表，支持精确匹配和部分匹配（主版本+次版本）查询。</para>
/// This class maintains a registry of version-to-key mappings, supporting exact match and partial match (major + minor) lookups.
/// </remarks>
public static class NtpiVersionRegistry
{
    private static readonly Dictionary<(ulong Major, ulong Minor, ulong Patch), Dictionary<int, NtpiVersionKey>> VersionKeyMap = new()
    {
        {
            (1, 3, 0), new Dictionary<int, NtpiVersionKey>
            {
                {
                    1, new NtpiVersionKey(
                        HexToBytes("08ed9260dec3807aac3ec00e765186cf4b9c677601ba844f8ec3e8c2fe1e11cb"),
                        HexToBytes("0797205f6b02c0232cd2798795ba588d"))
                },
                {
                    2, new NtpiVersionKey(
                        HexToBytes("7cec0ee7e63a703197afa8e09ce40f9b10a5fded6e5f04cb4ba7a435ed600288"),
                        HexToBytes("01c5aaae7c4001592ea6a2310364a9a1"))
                },
                {
                    3, new NtpiVersionKey(
                        HexToBytes("76fa1a8d6663aae8b964470c384508f7f974d21af2535cd3549c7c51ed68b0e6"),
                        HexToBytes("de930fcc2c37009400e21dfa9f7d1363"))
                },
                {
                    4, new NtpiVersionKey(
                        HexToBytes("1c37c2a0b579512481e8529532909c7c1be72f9bb5e1a4610328a5e2b67c10f4"),
                        HexToBytes("ab15d90ce88a83680a4074d5bb96d94c"))
                },
                {
                    5, new NtpiVersionKey(
                        HexToBytes("4ae22e3ae6ff0b65d06fa18df4f99ae59e6a90cb92ca03de65b64fc0fac958ce"),
                        HexToBytes("eaaa17604ad7dae5773639c217978da5"))
                },
            }
        }
    };

    private static readonly object RegistryLock = new object();

    /// <summary>
    /// <para>二级索引字典，用于按 (Major, Minor) 部分匹配快速查找，避免线性遍历。</para>
    /// Secondary index dictionary for fast partial match by (Major, Minor), avoiding linear traversal.
    /// </summary>
    private static readonly Dictionary<(ulong Major, ulong Minor), Dictionary<int, NtpiVersionKey>> MajorMinorIndex = BuildMajorMinorIndex();

    /// <summary>
    /// <para>从 VersionKeyMap 构建 (Major, Minor) 二级索引。</para>
    /// Builds the (Major, Minor) secondary index from VersionKeyMap.
    /// </summary>
    private static Dictionary<(ulong Major, ulong Minor), Dictionary<int, NtpiVersionKey>> BuildMajorMinorIndex()
    {
        var index = new Dictionary<(ulong Major, ulong Minor), Dictionary<int, NtpiVersionKey>>();
        foreach (var entry in VersionKeyMap)
        {
            var key = (entry.Key.Major, entry.Key.Minor);
            if (!index.ContainsKey(key))
            {
                index[key] = entry.Value;
            }
        }
        return index;
    }

    /// <summary>
    /// <para>根据版本号获取对应的加密密钥字典。</para>
    /// Retrieves the encryption key dictionary for the specified version.
    /// </summary>
    /// <param name="major">
    /// <para>主版本号。</para>
    /// The major version number.
    /// </param>
    /// <param name="minor">
    /// <para>次版本号。</para>
    /// The minor version number.
    /// </param>
    /// <param name="patch">
    /// <para>修订版本号。</para>
    /// The patch version number.
    /// </param>
    /// <returns>
    /// <para>如果找到匹配版本，返回密钥索引到 <see cref="NtpiVersionKey"/> 的字典；否则返回 null。优先进行精确匹配（主版本+次版本+修订版本），若无精确匹配则尝试部分匹配（主版本+次版本）。</para>
    /// A dictionary mapping key indices to <see cref="NtpiVersionKey"/> if a matching version is found; otherwise, null. Exact match (major + minor + patch) is attempted first, then partial match (major + minor) is used as a fallback.
    /// </returns>
    public static Dictionary<int, NtpiVersionKey>? GetKeysForVersion(ulong major, ulong minor, ulong patch)
    {
        lock (RegistryLock)
        {
            if (VersionKeyMap.TryGetValue((major, minor, patch), out var keys))
                return keys;

            // Use secondary index for O(1) partial match instead of O(n) linear scan
            if (MajorMinorIndex.TryGetValue((major, minor), out var partialKeys))
                return partialKeys;

            return null;
        }
    }

    /// <summary>
    /// <para>注册指定版本的加密密钥字典。</para>
    /// Registers the encryption key dictionary for the specified version.
    /// </summary>
    /// <param name="major">
    /// <para>主版本号。</para>
    /// The major version number.
    /// </param>
    /// <param name="minor">
    /// <para>次版本号。</para>
    /// The minor version number.
    /// </param>
    /// <param name="patch">
    /// <para>修订版本号。</para>
    /// The patch version number.
    /// </param>
    /// <param name="keys">
    /// <para>密钥索引到 <see cref="NtpiVersionKey"/> 的字典。</para>
    /// A dictionary mapping key indices to <see cref="NtpiVersionKey"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="keys"/> 为 null。</para>
    /// <paramref name="keys"/> is null.
    /// </exception>
    public static void RegisterVersion(ulong major, ulong minor, ulong patch, Dictionary<int, NtpiVersionKey> keys)
    {
        if (keys is null)
            throw new ArgumentNullException(nameof(keys));

        lock (RegistryLock)
        {
            VersionKeyMap[(major, minor, patch)] = keys;

            // Maintain the secondary index: only add if no entry exists for this (Major, Minor)
            var majorMinorKey = (major, minor);
            if (!MajorMinorIndex.ContainsKey(majorMinorKey))
            {
                MajorMinorIndex[majorMinorKey] = keys;
            }
        }
    }

    private static byte[] HexToBytes(string hex)
    {
        if (hex.Length % 2 != 0)
            throw new FormatException($"Hex string has an odd length: {hex.Length}");

        var bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            int high = HexCharToInt(hex[i * 2]);
            int low = HexCharToInt(hex[i * 2 + 1]);
            bytes[i] = (byte)((high << 4) | low);
        }
        return bytes;
    }

    private static int HexCharToInt(char c)
    {
        if (c >= '0' && c <= '9')
            return c - '0';
        if (c >= 'a' && c <= 'f')
            return c - 'a' + 10;
        if (c >= 'A' && c <= 'F')
            return c - 'A' + 10;
        throw new FormatException($"Invalid hex character: '{c}'");
    }
}
