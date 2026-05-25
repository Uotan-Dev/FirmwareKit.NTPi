namespace FirmwareKit.NTPi.Models;

/// <summary>
/// <para>包含 NTPI 固件包完整解析结果的类，包括头部、区域数据、文件条目和提取的文件。</para>
/// Contains the complete parsing result of an NTPI firmware package, including header, region data, file entries, and extracted files.
/// </summary>
public class NtpiParsedFile
{
    /// <summary>
    /// <para>NTPI 文件头部信息。</para>
    /// The NTPI file header information.
    /// </summary>
    public NtpiHeader Header { get; init; }

    /// <summary>
    /// <para>区域数据字典，键为区域类型，值为解密后的有效载荷数据（区域类型 1-5 为解密数据，区域类型 6 为原始数据）。</para>
    /// The region data dictionary, keyed by region type, with decrypted payload data as values (decrypted for region types 1-5, raw for region type 6).
    /// </summary>
    public Dictionary<RegionType, byte[]> Regions { get; init; } = new();

    /// <summary>
    /// <para>文件索引条目列表。</para>
    /// The list of file index entries.
    /// </summary>
    public List<FileEntry> FileEntries { get; init; } = new();

    /// <summary>
    /// <para>提取的文件字典，键为文件名，值为解压后的文件数据。</para>
    /// The extracted files dictionary, keyed by file name, with decompressed file data as values.
    /// </summary>
    public Dictionary<string, byte[]> ExtractedFiles { get; init; } = new();
}
