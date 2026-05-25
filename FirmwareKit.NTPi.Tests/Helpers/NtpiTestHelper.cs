using FirmwareKit.NTPi.Compression;
using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Models;
using System.Security.Cryptography;

namespace FirmwareKit.NTPi.Tests.Helpers;

/// <summary>
/// <para>提供 NTPI 测试中常用的辅助方法，如临时目录管理和测试数据生成。</para>
/// Provides common helper methods for NTPI tests, such as temporary directory management and test data generation.
/// </summary>
public static class NtpiTestHelper
{
    /// <summary>
    /// <para>创建一个具有唯一名称的临时目录并返回其路径。</para>
    /// Creates a temporary directory with a unique name and returns its path.
    /// </summary>
    /// <returns>
    /// <para>新创建的临时目录的完整路径。</para>
    /// The full path of the newly created temporary directory.
    /// </returns>
    public static string CreateTempDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), $"NTPi_Test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// <para>递归删除指定目录（如果存在）。</para>
    /// Recursively deletes the specified directory if it exists.
    /// </summary>
    /// <param name="path">
    /// <para>要删除的目录路径。</para>
    /// The directory path to delete.
    /// </param>
    public static void CleanupDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, true);
        }
    }

    /// <summary>
    /// <para>使用 NtpiWriter 在内存中创建一个完整的 NTPI 文件并返回其字节数据。</para>
    /// Creates a complete NTPI file in memory using NtpiWriter and returns its byte data.
    /// </summary>
    /// <param name="files">
    /// <para>文件名到文件数据的映射字典。</para>
    /// Dictionary mapping file names to file data.
    /// </param>
    /// <param name="major">
    /// <para>主版本号，默认为 1。</para>
    /// The major version number, default is 1.
    /// </param>
    /// <param name="minor">
    /// <para>次版本号，默认为 3。</para>
    /// The minor version number, default is 3.
    /// </param>
    /// <param name="patch">
    /// <para>修订版本号，默认为 0。</para>
    /// The patch version number, default is 0.
    /// </param>
    /// <returns>
    /// <para>NTPI 文件的完整字节数据。</para>
    /// The complete byte data of the NTPI file.
    /// </returns>
    public static byte[] CreateTestNtpiFile(
        Dictionary<string, byte[]> files,
        ulong major = 1,
        ulong minor = 3,
        ulong patch = 0)
    {
        string tempDir = CreateTempDirectory();
        try
        {
            string ntpiPath = CreateTestNtpiFileOnDisk(files, tempDir, major, minor, patch);
            return File.ReadAllBytes(ntpiPath);
        }
        finally
        {
            CleanupDirectory(tempDir);
        }
    }

    /// <summary>
    /// <para>使用 NtpiWriter 在磁盘上创建一个完整的 NTPI 文件并返回文件路径。</para>
    /// Creates a complete NTPI file on disk using NtpiWriter and returns the file path.
    /// </summary>
    /// <param name="files">
    /// <para>文件名到文件数据的映射字典。</para>
    /// Dictionary mapping file names to file data.
    /// </param>
    /// <param name="tempDir">
    /// <para>临时目录路径，用于存放生成的 NTPI 文件。</para>
    /// Temporary directory path for storing the generated NTPI file.
    /// </param>
    /// <param name="major">
    /// <para>主版本号，默认为 1。</para>
    /// The major version number, default is 1.
    /// </param>
    /// <param name="minor">
    /// <para>次版本号，默认为 3。</para>
    /// The minor version number, default is 3.
    /// </param>
    /// <param name="patch">
    /// <para>修订版本号，默认为 0。</para>
    /// The patch version number, default is 0.
    /// </param>
    /// <returns>
    /// <para>生成的 NTPI 文件的完整路径。</para>
    /// The full path of the generated NTPI file.
    /// </returns>
    public static string CreateTestNtpiFileOnDisk(
        Dictionary<string, byte[]> files,
        string tempDir,
        ulong major = 1,
        ulong minor = 3,
        ulong patch = 0)
    {
        var entries = files.Keys.Select(name => new FileEntry { Name = name }).ToList();
        string outputPath = Path.Combine(tempDir, $"test_{Guid.NewGuid():N}.ntpi");

        using var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
        writer.PackFromEntries(entries, files, outputPath, major, minor, patch);

        return outputPath;
    }

    /// <summary>
    /// <para>生成指定数量的随机测试文件数据。</para>
    /// Generates random test file data for the specified number of files.
    /// </summary>
    /// <param name="count">
    /// <para>要生成的文件数量。</para>
    /// The number of files to generate.
    /// </param>
    /// <param name="minSize">
    /// <para>每个文件的最小字节数，默认为 100。</para>
    /// The minimum size of each file in bytes, default is 100.
    /// </param>
    /// <param name="maxSize">
    /// <para>每个文件的最大字节数，默认为 1000。</para>
    /// The maximum size of each file in bytes, default is 1000.
    /// </param>
    /// <returns>
    /// <para>文件名到随机字节数据的映射字典。</para>
    /// Dictionary mapping file names to random byte data.
    /// </returns>
    public static Dictionary<string, byte[]> CreateSampleFiles(
        int count,
        int minSize = 100,
        int maxSize = 1000)
    {
        var files = new Dictionary<string, byte[]>();
        var rng = RandomNumberGenerator.Create();

        for (int i = 0; i < count; i++)
        {
            int size = minSize + (int)(GetRandomUInt32(rng) % (uint)(maxSize - minSize + 1));
            byte[] data = new byte[size];
            rng.GetBytes(data);
            files[$"test_file_{i}.bin"] = data;
        }

        return files;
    }

    /// <summary>
    /// <para>从加密随机数生成器获取一个随机的 UInt32 值。</para>
    /// Gets a random UInt32 value from the cryptographic random number generator.
    /// </summary>
    /// <param name="rng">
    /// <para>随机数生成器实例。</para>
    /// The random number generator instance.
    /// </param>
    /// <returns>
    /// <para>随机的 UInt32 值。</para>
    /// A random UInt32 value.
    /// </returns>
    private static uint GetRandomUInt32(RandomNumberGenerator rng)
    {
        byte[] bytes = new byte[4];
        rng.GetBytes(bytes);
        return BitConverter.ToUInt32(bytes, 0);
    }
}
