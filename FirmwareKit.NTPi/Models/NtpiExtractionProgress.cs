namespace FirmwareKit.NTPi.Models;

/// <summary>
/// <para>表示 NTPI 固件包解包进度的类。</para>
/// Represents the extraction progress of an NTPI firmware package.
/// </summary>
public class NtpiExtractionProgress
{
    /// <summary>
    /// <para>待提取的文件总数。</para>
    /// The total number of files to extract.
    /// </summary>
    public int TotalFiles { get; init; }

    /// <summary>
    /// <para>已完成提取的文件数。</para>
    /// The number of files that have been extracted.
    /// </summary>
    public int CompletedFiles { get; init; }

    /// <summary>
    /// <para>当前正在提取的文件名称。</para>
    /// The name of the file currently being extracted.
    /// </summary>
    public string CurrentFileName { get; init; } = string.Empty;
}
