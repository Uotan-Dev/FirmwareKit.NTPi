namespace FirmwareKit.NTPi.Models;

/// <summary>
/// <para>包含 NTPI 固件包文件基本信息的类，包括版本号、区域列表和文件条目。</para>
/// Contains basic information about an NTPI firmware package file, including version numbers, region list, and file entries.
/// </summary>
public class NtpiFileInfo
{
    /// <summary>
    /// <para>主版本号。</para>
    /// The major version number.
    /// </summary>
    public ulong MajorVersion { get; init; }

    /// <summary>
    /// <para>次版本号。</para>
    /// The minor version number.
    /// </summary>
    public ulong MinorVersion { get; init; }

    /// <summary>
    /// <para>修订版本号。</para>
    /// The patch version number.
    /// </summary>
    public ulong PatchVersion { get; init; }

    /// <summary>
    /// <para>区域列表，包含区域类型和大小。</para>
    /// The list of regions, containing region type and size.
    /// </summary>
    public List<(RegionType Type, long Size)> Regions { get; init; } = new();

    /// <summary>
    /// <para>文件索引条目列表。</para>
    /// The list of file index entries.
    /// </summary>
    public List<FileEntry> FileEntries { get; init; } = new();
}
