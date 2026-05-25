using FirmwareKit.NTPi.Compression;
using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Exceptions;
using FirmwareKit.NTPi.Helpers;
using FirmwareKit.NTPi.Models;
using FirmwareKit.NTPi.Writer;
using System.Buffers;

namespace FirmwareKit.NTPi;

/// <summary>
/// <para>NTPI 固件包写入器，用于将文件打包为 NTPI 格式。</para>
/// NTPI firmware package writer for packing files into NTPI format.
/// </summary>
/// <remarks>
/// <para>此类实现 IDisposable 接口，使用完毕后应调用 <see cref="Dispose()"/> 方法释放资源。</para>
/// This class implements the IDisposable interface. Call <see cref="Dispose()"/> to release resources when done.
/// <para>打包流程：扫描文件 → LZMA2 压缩 → AES-CBC 加密 → 组装 Region6 → 生成 FileIndex.xml 和 KeyMap → 加密元数据区域 → 写入 NTPI 文件。</para>
/// Packing process: scan files → LZMA2 compression → AES-CBC encryption → assemble Region6 → generate FileIndex.xml and KeyMap → encrypt metadata regions → write NTPI file.
/// <para>使用 Span-based 结构体序列化和 ArrayPool 优化内存分配。</para>
/// Uses Span-based struct serialization and ArrayPool for optimized memory allocation.
/// </remarks>
public class NtpiWriter : IDisposable
{
    private readonly ICryptoProvider _cryptoProvider;
    private readonly ILzma2Compressor _compressor;
    private readonly NtpiFileProcessor _fileProcessor;
    private readonly NtpiRegionBuilder _regionBuilder;
    private volatile bool _disposed;

    private const int NtpiHeaderSize = 48;
    private const int KeyMapEntrySize = 32;
    private const int DefaultKeyMapEntries = 128;
    private const int DefaultBufferSize = 81920;

    /// <summary>
    /// <para>使用指定的加密提供者和压缩器初始化 <see cref="NtpiWriter"/> 类的新实例。</para>
    /// Initializes a new instance of the <see cref="NtpiWriter"/> class with the specified crypto provider and compressor.
    /// </summary>
    /// <param name="cryptoProvider">
    /// <para>AES-256-CBC 加密解密服务提供者。</para>
    /// The AES-256-CBC encryption and decryption service provider.
    /// </param>
    /// <param name="compressor">
    /// <para>LZMA2 压缩解压服务提供者。</para>
    /// The LZMA2 compression and decompression service provider.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="cryptoProvider"/> 或 <paramref name="compressor"/> 为 null。</para>
    /// <paramref name="cryptoProvider"/> or <paramref name="compressor"/> is null.
    /// </exception>
    public NtpiWriter(ICryptoProvider cryptoProvider, ILzma2Compressor compressor)
    {
        _cryptoProvider = cryptoProvider ?? throw new ArgumentNullException(nameof(cryptoProvider));
        _compressor = compressor ?? throw new ArgumentNullException(nameof(compressor));
        _fileProcessor = new NtpiFileProcessor(cryptoProvider, compressor);
        _regionBuilder = new NtpiRegionBuilder(cryptoProvider);
    }

    /// <summary>
    /// <para>将指定目录中的文件打包为 NTPI 固件包文件。</para>
    /// Pack files from the specified directory into an NTPI firmware package file.
    /// </summary>
    /// <param name="inputDir">
    /// <para>包含要打包文件的输入目录路径。</para>
    /// The input directory path containing files to pack.
    /// </param>
    /// <param name="outputFile">
    /// <para>输出的 NTPI 固件包文件路径。</para>
    /// The output NTPI firmware package file path.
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
    /// <param name="progress">
    /// <para>打包进度报告器（可选）。</para>
    /// The pack progress reporter (optional).
    /// </param>
    /// <param name="maxDegreeOfParallelism">
    /// <para>并行处理的最大度数（默认为 1，即顺序处理）。</para>
    /// The maximum degree of parallelism (default is 1, sequential processing).
    /// </param>
    /// <param name="customRegionPayloads">
    /// <para>自定义区域载荷字典（可选），键为区域类型，值为自定义字节数据。</para>
    /// Custom region payload dictionary (optional). Keys are region types, values are custom byte data.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="inputDir"/> 或 <paramref name="outputFile"/> 为 null。</para>
    /// <paramref name="inputDir"/> or <paramref name="outputFile"/> is null.
    /// </exception>
    /// <exception cref="DirectoryNotFoundException">
    /// <para><paramref name="inputDir"/> 指定的目录不存在。</para>
    /// The directory specified by <paramref name="inputDir"/> does not exist.
    /// </exception>
    /// <exception cref="UnsupportedVersionException">
    /// <para>指定的版本号没有对应的加密密钥。</para>
    /// The specified version does not have corresponding encryption keys.
    /// </exception>
    /// <example>
    /// <code>
    /// using var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
    /// writer.Pack(@"C:\firmware_files", @"C:\output.ntpi", major: 1, minor: 3, patch: 0);
    /// </code>
    /// </example>
    public void Pack(string inputDir, string outputFile, ulong major = 1, ulong minor = 3, ulong patch = 0,
        IProgress<NtpiPackProgress>? progress = null, int maxDegreeOfParallelism = 1,
        Dictionary<RegionType, byte[]>? customRegionPayloads = null)
    {
        ThrowIfDisposed();

        if (inputDir is null)
            throw new ArgumentNullException(nameof(inputDir));

        if (outputFile is null)
            throw new ArgumentNullException(nameof(outputFile));

        if (!Directory.Exists(inputDir))
            throw new DirectoryNotFoundException($"Input directory not found: {inputDir}");

        var files = Directory.GetFiles(inputDir, "*", SearchOption.AllDirectories);
        var entries = new List<FileEntry>();
        var fileData = new Dictionary<string, byte[]>();

        foreach (var filePath in files.OrderBy(f => f, StringComparer.Ordinal))
        {
            string relativePath = GetRelativePath(inputDir, filePath).Replace('\\', '/');

            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, DefaultBufferSize, FileOptions.SequentialScan);
            byte[] data = new byte[fs.Length];
            int totalRead = 0;
            while (totalRead < data.Length)
            {
                int bytesRead = fs.Read(data, totalRead, data.Length - totalRead);
                if (bytesRead == 0) break;
                totalRead += bytesRead;
            }

            entries.Add(new FileEntry { Name = relativePath });
            fileData[relativePath] = data;
        }

        PackFromEntries(entries, fileData, outputFile, major, minor, patch, progress, maxDegreeOfParallelism, customRegionPayloads);
    }

    /// <summary>
    /// <para>异步将指定目录中的文件打包为 NTPI 固件包文件。</para>
    /// Asynchronously packs files from the specified directory into an NTPI firmware package file.
    /// </summary>
    /// <param name="inputDir">
    /// <para>包含要打包文件的输入目录路径。</para>
    /// The input directory path containing files to pack.
    /// </param>
    /// <param name="outputFile">
    /// <para>输出的 NTPI 固件包文件路径。</para>
    /// The output NTPI firmware package file path.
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
    /// <param name="progress">
    /// <para>打包进度报告器（可选）。</para>
    /// The pack progress reporter (optional).
    /// </param>
    /// <param name="maxDegreeOfParallelism">
    /// <para>并行处理的最大度数（默认为 1，即顺序处理）。</para>
    /// The maximum degree of parallelism (default is 1, sequential processing).
    /// </param>
    /// <param name="customRegionPayloads">
    /// <para>自定义区域载荷字典（可选），键为区域类型，值为自定义字节数据。</para>
    /// Custom region payload dictionary (optional). Keys are region types, values are custom byte data.
    /// </param>
    /// <param name="cancellationToken">
    /// <para>取消令牌。</para>
    /// The cancellation token.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="inputDir"/> 或 <paramref name="outputFile"/> 为 null。</para>
    /// <paramref name="inputDir"/> or <paramref name="outputFile"/> is null.
    /// </exception>
    /// <exception cref="DirectoryNotFoundException">
    /// <para><paramref name="inputDir"/> 指定的目录不存在。</para>
    /// The directory specified by <paramref name="inputDir"/> does not exist.
    /// </exception>
    /// <exception cref="UnsupportedVersionException">
    /// <para>指定的版本号没有对应的加密密钥。</para>
    /// The specified version does not have corresponding encryption keys.
    /// </exception>
    public async Task PackAsync(string inputDir, string outputFile, ulong major = 1, ulong minor = 3, ulong patch = 0,
        IProgress<NtpiPackProgress>? progress = null, int maxDegreeOfParallelism = 1,
        Dictionary<RegionType, byte[]>? customRegionPayloads = null,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (inputDir is null)
            throw new ArgumentNullException(nameof(inputDir));

        if (outputFile is null)
            throw new ArgumentNullException(nameof(outputFile));

        if (!Directory.Exists(inputDir))
            throw new DirectoryNotFoundException($"Input directory not found: {inputDir}");

        var files = Directory.GetFiles(inputDir, "*", SearchOption.AllDirectories);
        var entries = new List<FileEntry>();
        var fileData = new Dictionary<string, byte[]>();

        foreach (var filePath in files.OrderBy(f => f, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();

            string relativePath = GetRelativePath(inputDir, filePath).Replace('\\', '/');

            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, DefaultBufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
            byte[] data = new byte[fs.Length];
            int totalRead = 0;
            while (totalRead < data.Length)
            {
                int bytesRead = await fs.ReadAsync(data, totalRead, data.Length - totalRead, cancellationToken).ConfigureAwait(false);
                if (bytesRead == 0) break;
                totalRead += bytesRead;
            }

            entries.Add(new FileEntry { Name = relativePath });
            fileData[relativePath] = data;
        }

        await Task.Run(() => PackFromEntries(entries, fileData, outputFile, major, minor, patch, progress, maxDegreeOfParallelism, customRegionPayloads), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// <para>使用预定义的文件条目和数据将文件打包为 NTPI 固件包文件。</para>
    /// Pack files into an NTPI firmware package file using pre-defined entries and data.
    /// </summary>
    /// <param name="entries">
    /// <para>文件条目集合，包含文件名等信息。</para>
    /// The collection of file entries containing file names and other information.
    /// </param>
    /// <param name="fileData">
    /// <para>文件名到文件字节数据的映射字典。</para>
    /// The dictionary mapping file names to file byte data.
    /// </param>
    /// <param name="outputFile">
    /// <para>输出的 NTPI 固件包文件路径。</para>
    /// The output NTPI firmware package file path.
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
    /// <param name="progress">
    /// <para>打包进度报告器（可选）。</para>
    /// The pack progress reporter (optional).
    /// </param>
    /// <param name="maxDegreeOfParallelism">
    /// <para>并行处理的最大度数（默认为 1，即顺序处理）。</para>
    /// The maximum degree of parallelism (default is 1, sequential processing).
    /// </param>
    /// <param name="customRegionPayloads">
    /// <para>自定义区域载荷字典（可选），键为区域类型，值为自定义字节数据。未指定的区域使用默认的最小化 XML。</para>
    /// Custom region payload dictionary (optional). Keys are region types, values are custom byte data. Unspecified regions use default minimal XML.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="entries"/>、<paramref name="fileData"/> 或 <paramref name="outputFile"/> 为 null。</para>
    /// <paramref name="entries"/>, <paramref name="fileData"/>, or <paramref name="outputFile"/> is null.
    /// </exception>
    /// <exception cref="UnsupportedVersionException">
    /// <para>指定的版本号没有对应的加密密钥，或缺少必要的区域密钥。</para>
    /// The specified version does not have corresponding encryption keys, or required region keys are missing.
    /// </exception>
    /// <example>
    /// <code>
    /// var entries = new List&lt;FileEntry&gt; { new FileEntry { Name = "boot.img" } };
    /// var fileData = new Dictionary&lt;string, byte[]&gt; { ["boot.img"] = File.ReadAllBytes("boot.img") };
    /// using var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
    /// writer.PackFromEntries(entries, fileData, @"C:\output.ntpi");
    /// </code>
    /// </example>
    public void PackFromEntries(
        IEnumerable<FileEntry> entries,
        Dictionary<string, byte[]> fileData,
        string outputFile,
        ulong major = 1,
        ulong minor = 3,
        ulong patch = 0,
        IProgress<NtpiPackProgress>? progress = null,
        int maxDegreeOfParallelism = 1,
        Dictionary<RegionType, byte[]>? customRegionPayloads = null)
    {
        ThrowIfDisposed();

        if (entries is null)
            throw new ArgumentNullException(nameof(entries));

        if (fileData is null)
            throw new ArgumentNullException(nameof(fileData));

        if (outputFile is null)
            throw new ArgumentNullException(nameof(outputFile));

        // Get version keys
        var versionKeys = NtpiVersionRegistry.GetKeysForVersion(major, minor, patch)
            ?? throw new UnsupportedVersionException(major, minor, patch);

        // Validate all required region keys (1-5) are present
        for (int i = 1; i <= 5; i++)
        {
            if (!versionKeys.ContainsKey(i))
                throw new UnsupportedVersionException(major, minor, patch);
        }

        var entryList = entries.ToList();

        // Generate KeyMap with enough entries for all files
        int keyMapEntries = Math.Max(DefaultKeyMapEntries, entryList.Count);
        byte[] keyMap = NtpiPaddingHelper.GenerateRandomBytes(keyMapEntries * KeyMapEntrySize);
        var keyMapProvider = new KeyMapKeyProvider(keyMap);
        byte[] zeroIv = KeyMapKeyProvider.GetZeroIv();

        // Pre-compute key indices to avoid O(n²) inside parallel loop
        int fileCount = entryList.Count;
        var keyIndices = new int[fileCount];
        int validCount = 0;
        for (int i = 0; i < fileCount; i++)
        {
            if (fileData.ContainsKey(entryList[i].Name))
            {
                keyIndices[i] = validCount;
                validCount++;
            }
            else
            {
                keyIndices[i] = -1;
            }
        }

        // Process files: compress and encrypt in parallel
        var processedResults = _fileProcessor.ProcessFiles(
            entryList, fileData, keyMapProvider, zeroIv, keyIndices, maxDegreeOfParallelism, progress);

        // Build regions (Region6 + encrypted Region 1-5)
        var buildResult = _regionBuilder.BuildRegions(
            processedResults, fileCount, keyMap, versionKeys, major, minor, patch, customRegionPayloads, progress);

        // Write output file with rollback on failure
        string? outputDir = Path.GetDirectoryName(outputFile);
        if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
            Directory.CreateDirectory(outputDir);

        try
        {
            using var outputStream = new FileStream(outputFile, FileMode.Create, FileAccess.Write, FileShare.None, DefaultBufferSize, FileOptions.SequentialScan);

            progress?.Report(new NtpiPackProgress
            {
                TotalFiles = fileCount,
                CompletedFiles = fileCount,
                CurrentFileName = string.Empty,
                Phase = NtpiPackPhase.WritingRegions
            });

            // Write NtpiHeader using ArrayPool
            byte[] ntpiHeaderBytes = ArrayPool<byte>.Shared.Rent(NtpiHeaderSize);
            try
            {
                StructHelper.WriteNtpiHeader(buildResult.Header, ntpiHeaderBytes);
                outputStream.Write(ntpiHeaderBytes, 0, NtpiHeaderSize);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(ntpiHeaderBytes);
            }

            // Write encrypted regions 1-5
            foreach (var encryptedRegion in buildResult.EncryptedRegions)
            {
                outputStream.Write(encryptedRegion, 0, encryptedRegion.Length);
            }

            progress?.Report(new NtpiPackProgress
            {
                TotalFiles = fileCount,
                CompletedFiles = fileCount,
                CurrentFileName = string.Empty,
                Phase = NtpiPackPhase.WritingRegion6
            });

            // Write Region6 raw data
            outputStream.Write(buildResult.Region6Data, 0, buildResult.Region6Length);

            progress?.Report(new NtpiPackProgress
            {
                TotalFiles = fileCount,
                CompletedFiles = fileCount,
                CurrentFileName = string.Empty,
                Phase = NtpiPackPhase.Completed
            });
        }
        catch
        {
            // Rollback: delete partial output file on failure
            try
            {
                if (File.Exists(outputFile))
                    File.Delete(outputFile);
            }
            catch
            {
                // Swallow rollback cleanup errors to preserve original exception
            }
            throw;
        }
    }

    /// <summary>
    /// <para>异步使用预定义的文件条目和数据将文件打包为 NTPI 固件包文件。</para>
    /// Asynchronously packs files into an NTPI firmware package file using pre-defined entries and data.
    /// </summary>
    /// <param name="entries">
    /// <para>文件条目集合。</para>
    /// The collection of file entries.
    /// </param>
    /// <param name="fileData">
    /// <para>文件名到文件字节数据的映射字典。</para>
    /// The dictionary mapping file names to file byte data.
    /// </param>
    /// <param name="outputFile">
    /// <para>输出的 NTPI 固件包文件路径。</para>
    /// The output NTPI firmware package file path.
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
    /// <param name="progress">
    /// <para>打包进度报告器（可选）。</para>
    /// The pack progress reporter (optional).
    /// </param>
    /// <param name="maxDegreeOfParallelism">
    /// <para>并行处理的最大度数（默认为 1，即顺序处理）。</para>
    /// The maximum degree of parallelism (default is 1, sequential processing).
    /// </param>
    /// <param name="customRegionPayloads">
    /// <para>自定义区域载荷字典（可选），键为区域类型，值为自定义字节数据。</para>
    /// Custom region payload dictionary (optional). Keys are region types, values are custom byte data.
    /// </param>
    /// <param name="cancellationToken">
    /// <para>取消令牌。</para>
    /// The cancellation token.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="entries"/>、<paramref name="fileData"/> 或 <paramref name="outputFile"/> 为 null。</para>
    /// <paramref name="entries"/>, <paramref name="fileData"/>, or <paramref name="outputFile"/> is null.
    /// </exception>
    /// <exception cref="UnsupportedVersionException">
    /// <para>指定的版本号没有对应的加密密钥，或缺少必要的区域密钥。</para>
    /// The specified version does not have corresponding encryption keys, or required region keys are missing.
    /// </exception>
    public async Task PackFromEntriesAsync(
        IEnumerable<FileEntry> entries,
        Dictionary<string, byte[]> fileData,
        string outputFile,
        ulong major = 1,
        ulong minor = 3,
        ulong patch = 0,
        IProgress<NtpiPackProgress>? progress = null,
        int maxDegreeOfParallelism = 1,
        Dictionary<RegionType, byte[]>? customRegionPayloads = null,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Run(() => PackFromEntries(entries, fileData, outputFile, major, minor, patch, progress, maxDegreeOfParallelism, customRegionPayloads), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// <para>计算相对于基础目录的相对路径。兼容 .NET Standard 2.0。</para>
    /// Computes a relative path from the base directory. Compatible with .NET Standard 2.0.
    /// </summary>
    /// <param name="relativeTo">
    /// <para>基础目录路径。</para>
    /// The base directory path.
    /// </param>
    /// <param name="path">
    /// <para>目标路径。</para>
    /// The target path.
    /// </param>
    /// <returns>
    /// <para>从基础目录到目标路径的相对路径。</para>
    /// The relative path from the base directory to the target path.
    /// </returns>
    private static string GetRelativePath(string relativeTo, string path)
    {
#if NETCOREAPP2_0_OR_GREATER || NETSTANDARD2_1_OR_GREATER
        return Path.GetRelativePath(relativeTo, path);
#else
        if (relativeTo is null)
            throw new ArgumentNullException(nameof(relativeTo));
        if (path is null)
            throw new ArgumentNullException(nameof(path));

        string fullRelativeTo = Path.GetFullPath(relativeTo);
        string fullPath = Path.GetFullPath(path);

        if (!fullRelativeTo.EndsWith(Path.DirectorySeparatorChar.ToString()) &&
            !fullRelativeTo.EndsWith(Path.AltDirectorySeparatorChar.ToString()))
        {
            fullRelativeTo += Path.DirectorySeparatorChar;
        }

        if (fullPath.StartsWith(fullRelativeTo, StringComparison.OrdinalIgnoreCase))
        {
            return fullPath.Substring(fullRelativeTo.Length);
        }

        return fullPath;
#endif
    }

    /// <summary>
    /// <para>如果对象已被释放，则抛出 <see cref="ObjectDisposedException"/>。</para>
    /// Throws <see cref="ObjectDisposedException"/> if the object has been disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">
    /// <para>对象已被释放。</para>
    /// The object has been disposed.
    /// </exception>
    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(NtpiWriter));
    }

    /// <summary>
    /// <para>释放 <see cref="NtpiWriter"/> 使用的所有资源。</para>
    /// Releases all resources used by the <see cref="NtpiWriter"/>.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// <para>释放 <see cref="NtpiWriter"/> 使用的非托管资源，并可选地释放托管资源。</para>
    /// Releases the unmanaged resources used by the <see cref="NtpiWriter"/> and optionally releases the managed resources.
    /// </summary>
    /// <param name="disposing">
    /// <para>如果为 true，则同时释放托管资源和非托管资源；如果为 false，则仅释放非托管资源。</para>
    /// If true, releases both managed and unmanaged resources; if false, releases only unmanaged resources.
    /// </param>
    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        if (disposing)
        {
            // Dispose managed resources
        }

        _disposed = true;
    }
}
