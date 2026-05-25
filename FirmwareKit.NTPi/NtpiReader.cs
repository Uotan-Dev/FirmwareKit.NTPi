using FirmwareKit.NTPi.Compression;
using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Exceptions;
using FirmwareKit.NTPi.Models;
using FirmwareKit.NTPi.Reader;
using System.Buffers;

namespace FirmwareKit.NTPi;

/// <summary>
/// <para>NTPI 固件包读取器，提供读取文件信息、解包和解析功能。</para>
/// NTPI firmware package reader that provides functionality to read file information, unpack, and parse.
/// </summary>
/// <remarks>
/// <para>此类通过构造函数注入加密提供者和压缩器，实现依赖反转。使用完成后应调用 <see cref="Dispose()"/> 方法释放资源。</para>
/// This class implements dependency inversion through constructor injection of the crypto provider and compressor. Call <see cref="Dispose()"/> after use to release resources.
/// <para>支持异步 IO 操作和并行文件提取以提升性能。</para>
/// Supports async IO operations and parallel file extraction for improved performance.
/// </remarks>
public class NtpiReader : IDisposable
{
    private readonly NtpiRegionWalker _regionWalker;
    private readonly NtpiFileExtractor _fileExtractor;
    private volatile bool _disposed;

    private const int DefaultBufferSize = 81920;

    /// <summary>
    /// <para>使用指定的加密提供者和压缩器初始化 <see cref="NtpiReader"/> 类的新实例。</para>
    /// Initializes a new instance of the <see cref="NtpiReader"/> class with the specified crypto provider and compressor.
    /// </summary>
    /// <param name="cryptoProvider">
    /// <para>AES 加密解密服务提供者。</para>
    /// The AES encryption and decryption service provider.
    /// </param>
    /// <param name="compressor">
    /// <para>LZMA2 压缩解压服务提供者。</para>
    /// The LZMA2 compression and decompression service provider.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="cryptoProvider"/> 或 <paramref name="compressor"/> 为 null。</para>
    /// <paramref name="cryptoProvider"/> or <paramref name="compressor"/> is null.
    /// </exception>
    public NtpiReader(ICryptoProvider cryptoProvider, ILzma2Compressor compressor)
    {
        if (cryptoProvider is null)
            throw new ArgumentNullException(nameof(cryptoProvider));
        if (compressor is null)
            throw new ArgumentNullException(nameof(compressor));

        _regionWalker = new NtpiRegionWalker(cryptoProvider);
        _fileExtractor = new NtpiFileExtractor(cryptoProvider, compressor);
    }

    /// <summary>
    /// <para>读取 NTPI 固件包的文件信息，包括版本号、区域列表和文件条目，不提取文件。</para>
    /// Reads the file information of an NTPI firmware package, including version numbers, region list, and file entries, without extracting files.
    /// </summary>
    /// <param name="filePath">
    /// <para>NTPI 固件包文件的路径。</para>
    /// The path to the NTPI firmware package file.
    /// </param>
    /// <returns>
    /// <para>包含文件基本信息的 <see cref="NtpiFileInfo"/> 对象。</para>
    /// An <see cref="NtpiFileInfo"/> object containing basic file information.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="filePath"/> 为 null。</para>
    /// <paramref name="filePath"/> is null.
    /// </exception>
    /// <exception cref="FileNotFoundException">
    /// <para>指定路径的文件不存在。</para>
    /// The file at the specified path does not exist.
    /// </exception>
    /// <exception cref="InvalidFormatException">
    /// <para>文件格式无效，如魔数不正确或文件过小。</para>
    /// The file format is invalid, such as incorrect magic number or file too small.
    /// </exception>
    /// <exception cref="UnsupportedVersionException">
    /// <para>文件版本不受支持。</para>
    /// The file version is not supported.
    /// </exception>
    public NtpiFileInfo ReadInfo(string filePath)
    {
        ThrowIfDisposed();

        if (filePath is null)
            throw new ArgumentNullException(nameof(filePath));

        if (!File.Exists(filePath))
            throw new FileNotFoundException("NTPI file not found.", filePath);

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, DefaultBufferSize, FileOptions.SequentialScan);
        return ReadInfoCore(stream);
    }

    /// <summary>
    /// <para>异步读取 NTPI 固件包的文件信息，包括版本号、区域列表和文件条目，不提取文件。</para>
    /// Asynchronously reads the file information of an NTPI firmware package, including version numbers, region list, and file entries, without extracting files.
    /// </summary>
    /// <param name="filePath">
    /// <para>NTPI 固件包文件的路径。</para>
    /// The path to the NTPI firmware package file.
    /// </param>
    /// <param name="cancellationToken">
    /// <para>取消令牌。</para>
    /// The cancellation token.
    /// </param>
    /// <returns>
    /// <para>包含文件基本信息的 <see cref="NtpiFileInfo"/> 对象。</para>
    /// An <see cref="NtpiFileInfo"/> object containing basic file information.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="filePath"/> 为 null。</para>
    /// <paramref name="filePath"/> is null.
    /// </exception>
    /// <exception cref="FileNotFoundException">
    /// <para>指定路径的文件不存在。</para>
    /// The file at the specified path does not exist.
    /// </exception>
    /// <exception cref="InvalidFormatException">
    /// <para>文件格式无效，如魔数不正确或文件过小。</para>
    /// The file format is invalid, such as incorrect magic number or file too small.
    /// </exception>
    /// <exception cref="UnsupportedVersionException">
    /// <para>文件版本不受支持。</para>
    /// The file version is not supported.
    /// </exception>
    public async Task<NtpiFileInfo> ReadInfoAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (filePath is null)
            throw new ArgumentNullException(nameof(filePath));

        if (!File.Exists(filePath))
            throw new FileNotFoundException("NTPI file not found.", filePath);

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, DefaultBufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return await ReadInfoCoreAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// <para>将 NTPI 固件包解包到指定目录，执行两阶段解包：先提取区域，再从区域 6 提取文件。</para>
    /// Unpacks the NTPI firmware package to the specified directory, performing a two-stage unpack: first extracting regions, then extracting files from Region 6.
    /// </summary>
    /// <param name="filePath">
    /// <para>NTPI 固件包文件的路径。</para>
    /// The path to the NTPI firmware package file.
    /// </param>
    /// <param name="outputDir">
    /// <para>解包输出的目录路径。</para>
    /// The output directory path for unpacking.
    /// </param>
    /// <param name="progress">
    /// <para>可选的进度报告器，用于报告文件提取进度。</para>
    /// Optional progress reporter for reporting file extraction progress.
    /// </param>
    /// <param name="maxDegreeOfParallelism">
    /// <para>并行提取文件的最大并发度，默认为 1（顺序处理）。设为大于 1 可启用并行提取。</para>
    /// The maximum degree of parallelism for file extraction, default is 1 (sequential). Set to greater than 1 to enable parallel extraction.
    /// </param>
    /// <param name="fileFilter">
    /// <para>可选的文件过滤器，返回 true 表示提取该文件，返回 false 表示跳过。为 null 时提取所有文件。</para>
    /// Optional file filter that returns true to extract a file, false to skip. When null, all files are extracted.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="filePath"/> 或 <paramref name="outputDir"/> 为 null。</para>
    /// <paramref name="filePath"/> or <paramref name="outputDir"/> is null.
    /// </exception>
    /// <exception cref="FileNotFoundException">
    /// <para>指定路径的文件不存在。</para>
    /// The file at the specified path does not exist.
    /// </exception>
    /// <exception cref="InvalidFormatException">
    /// <para>文件格式无效。</para>
    /// The file format is invalid.
    /// </exception>
    /// <exception cref="UnsupportedVersionException">
    /// <para>文件版本不受支持。</para>
    /// The file version is not supported.
    /// </exception>
    /// <exception cref="IntegrityVerificationException">
    /// <para>文件哈希验证失败。</para>
    /// File hash verification failed.
    /// </exception>
    public void Unpack(string filePath, string outputDir, IProgress<NtpiExtractionProgress>? progress = null, int maxDegreeOfParallelism = 1, Func<string, bool>? fileFilter = null)
    {
        ThrowIfDisposed();

        if (filePath is null)
            throw new ArgumentNullException(nameof(filePath));

        if (outputDir is null)
            throw new ArgumentNullException(nameof(outputDir));

        if (!File.Exists(filePath))
            throw new FileNotFoundException("NTPI file not found.", filePath);

        if (!Directory.Exists(outputDir))
            Directory.CreateDirectory(outputDir);

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, DefaultBufferSize, FileOptions.SequentialScan);
        UnpackCore(stream, outputDir, progress, maxDegreeOfParallelism, fileFilter);
    }

    /// <summary>
    /// <para>异步将 NTPI 固件包解包到指定目录。</para>
    /// Asynchronously unpacks the NTPI firmware package to the specified directory.
    /// </summary>
    /// <param name="filePath">
    /// <para>NTPI 固件包文件的路径。</para>
    /// The path to the NTPI firmware package file.
    /// </param>
    /// <param name="outputDir">
    /// <para>解包输出的目录路径。</para>
    /// The output directory path for unpacking.
    /// </param>
    /// <param name="progress">
    /// <para>可选的进度报告器。</para>
    /// Optional progress reporter.
    /// </param>
    /// <param name="maxDegreeOfParallelism">
    /// <para>并行提取文件的最大并发度。</para>
    /// The maximum degree of parallelism for file extraction.
    /// </param>
    /// <param name="fileFilter">
    /// <para>可选的文件过滤器，返回 True 表示提取该文件，返回 False 表示跳过。为 null 时提取所有文件。</para>
    /// Optional file filter that returns true to extract a file, false to skip. When null, all files are extracted.
    /// </param>
    /// <param name="cancellationToken">
    /// <para>取消令牌。</para>
    /// The cancellation token.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="filePath"/> 或 <paramref name="outputDir"/> 为 null。</para>
    /// <paramref name="filePath"/> or <paramref name="outputDir"/> is null.
    /// </exception>
    /// <exception cref="FileNotFoundException">
    /// <para>指定路径的文件不存在。</para>
    /// The file at the specified path does not exist.
    /// </exception>
    /// <exception cref="InvalidFormatException">
    /// <para>文件格式无效。</para>
    /// The file format is invalid.
    /// </exception>
    /// <exception cref="UnsupportedVersionException">
    /// <para>文件版本不受支持。</para>
    /// The file version is not supported.
    /// </exception>
    /// <exception cref="IntegrityVerificationException">
    /// <para>文件哈希验证失败。</para>
    /// File hash verification failed.
    /// </exception>
    public async Task UnpackAsync(string filePath, string outputDir, IProgress<NtpiExtractionProgress>? progress = null, int maxDegreeOfParallelism = 1, Func<string, bool>? fileFilter = null, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (filePath is null)
            throw new ArgumentNullException(nameof(filePath));

        if (outputDir is null)
            throw new ArgumentNullException(nameof(outputDir));

        if (!File.Exists(filePath))
            throw new FileNotFoundException("NTPI file not found.", filePath);

        if (!Directory.Exists(outputDir))
            Directory.CreateDirectory(outputDir);

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, DefaultBufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await UnpackCoreAsync(stream, outputDir, progress, maxDegreeOfParallelism, fileFilter, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// <para>将 NTPI 固件包解析到内存中，返回包含所有区域数据和提取文件的对象。</para>
    /// Parses the NTPI firmware package into memory, returning an object containing all region data and extracted files.
    /// </summary>
    /// <param name="filePath">
    /// <para>NTPI 固件包文件的路径。</para>
    /// The path to the NTPI firmware package file.
    /// </param>
    /// <returns>
    /// <para>包含完整解析结果的 <see cref="NtpiParsedFile"/> 对象。</para>
    /// A <see cref="NtpiParsedFile"/> object containing the complete parsing result.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="filePath"/> 为 null。</para>
    /// <paramref name="filePath"/> is null.
    /// </exception>
    /// <exception cref="FileNotFoundException">
    /// <para>指定路径的文件不存在。</para>
    /// The file at the specified path does not exist.
    /// </exception>
    /// <exception cref="InvalidFormatException">
    /// <para>文件格式无效。</para>
    /// The file format is invalid.
    /// </exception>
    /// <exception cref="UnsupportedVersionException">
    /// <para>文件版本不受支持。</para>
    /// The file version is not supported.
    /// </exception>
    /// <exception cref="IntegrityVerificationException">
    /// <para>文件哈希验证失败。</para>
    /// File hash verification failed.
    /// </exception>
    public NtpiParsedFile Parse(string filePath)
    {
        ThrowIfDisposed();

        if (filePath is null)
            throw new ArgumentNullException(nameof(filePath));

        if (!File.Exists(filePath))
            throw new FileNotFoundException("NTPI file not found.", filePath);

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, DefaultBufferSize, FileOptions.SequentialScan);
        var (fileData, fileLength) = NtpiStreamHelper.ReadStreamToPool(stream);
        try
        {
            return ParseCore(fileData, fileLength);
        }
        finally
        {
            NtpiStreamHelper.ReturnPooledBuffer(fileData);
        }
    }

    /// <summary>
    /// <para>异步将 NTPI 固件包解析到内存中。</para>
    /// Asynchronously parses the NTPI firmware package into memory.
    /// </summary>
    /// <param name="filePath">
    /// <para>NTPI 固件包文件的路径。</para>
    /// The path to the NTPI firmware package file.
    /// </param>
    /// <param name="cancellationToken">
    /// <para>取消令牌。</para>
    /// The cancellation token.
    /// </param>
    /// <returns>
    /// <para>包含完整解析结果的 <see cref="NtpiParsedFile"/> 对象。</para>
    /// A <see cref="NtpiParsedFile"/> object containing the complete parsing result.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="filePath"/> 为 null。</para>
    /// <paramref name="filePath"/> is null.
    /// </exception>
    /// <exception cref="FileNotFoundException">
    /// <para>指定路径的文件不存在。</para>
    /// The file at the specified path does not exist.
    /// </exception>
    /// <exception cref="InvalidFormatException">
    /// <para>文件格式无效。</para>
    /// The file format is invalid.
    /// </exception>
    /// <exception cref="UnsupportedVersionException">
    /// <para>文件版本不受支持。</para>
    /// The file version is not supported.
    /// </exception>
    /// <exception cref="IntegrityVerificationException">
    /// <para>文件哈希验证失败。</para>
    /// File hash verification failed.
    /// </exception>
    public async Task<NtpiParsedFile> ParseAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (filePath is null)
            throw new ArgumentNullException(nameof(filePath));

        if (!File.Exists(filePath))
            throw new FileNotFoundException("NTPI file not found.", filePath);

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, DefaultBufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var (fileData, fileLength) = await NtpiStreamHelper.ReadStreamToPoolAsync(stream, cancellationToken).ConfigureAwait(false);
        try
        {
            return ParseCore(fileData, fileLength);
        }
        finally
        {
            NtpiStreamHelper.ReturnPooledBuffer(fileData);
        }
    }

    /// <summary>
    /// <para>释放 <see cref="NtpiReader"/> 使用的所有资源。</para>
    /// Releases all resources used by the <see cref="NtpiReader"/>.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// <para>释放 <see cref="NtpiReader"/> 使用的非托管资源，并可选择释放托管资源。</para>
    /// Releases the unmanaged resources used by the <see cref="NtpiReader"/> and optionally releases the managed resources.
    /// </summary>
    /// <param name="disposing">
    /// <para>如果为 true，则同时释放托管资源和非托管资源；如果为 false，则仅释放非托管资源。</para>
    /// If true, releases both managed and unmanaged resources; if false, releases only unmanaged resources.
    /// </param>
    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        _disposed = true;
    }

    private NtpiFileInfo ReadInfoCore(byte[] fileData, int fileLength)
    {
        var header = NtpiRegionWalker.ValidateAndReadHeader(fileData);
        var keyProvider = new VersionKeyProvider(header.VersionMajor, header.VersionMinor, header.VersionPatch);

        var result = new NtpiFileInfo
        {
            MajorVersion = header.VersionMajor,
            MinorVersion = header.VersionMinor,
            PatchVersion = header.VersionPatch
        };

        _regionWalker.WalkRegionChain(fileData, fileLength, header, keyProvider,
            onRegion: (type, size, payload, offset) =>
            {
                result.Regions.Add((type, size));

                if (type == RegionType.FileIndex && payload != null)
                {
                    result.FileEntries.AddRange(NtpiRegionWalker.ParseFileEntries(payload));
                }
            });

        return result;
    }

    private NtpiFileInfo ReadInfoCore(Stream stream)
    {
        var header = NtpiRegionWalker.ReadHeaderFromStream(stream);
        if (!header.IsValid())
            throw new InvalidFormatException(
                $"Invalid NTPI magic: expected 'NTPI', got '{header.GetMagicString()}'.");

        var keyProvider = new VersionKeyProvider(header.VersionMajor, header.VersionMinor, header.VersionPatch);

        var result = new NtpiFileInfo
        {
            MajorVersion = header.VersionMajor,
            MinorVersion = header.VersionMinor,
            PatchVersion = header.VersionPatch
        };

        _regionWalker.WalkRegionChainStreaming(stream, header, keyProvider,
            onRegion: (type, size, payload) =>
            {
                result.Regions.Add((type, size));

                if (type == RegionType.FileIndex && payload != null)
                {
                    result.FileEntries.AddRange(NtpiRegionWalker.ParseFileEntries(payload));
                }
            },
            onRegion6Offset: (offset, size) =>
            {
                result.Regions.Add((RegionType.Region6, size));
            });

        return result;
    }

    private void UnpackCore(byte[] fileData, int fileLength, string outputDir, IProgress<NtpiExtractionProgress>? progress, int maxDegreeOfParallelism, Func<string, bool>? fileFilter)
    {
        var header = NtpiRegionWalker.ValidateAndReadHeader(fileData);
        var keyProvider = new VersionKeyProvider(header.VersionMajor, header.VersionMinor, header.VersionPatch);

        long region6Offset = -1;
        long region6Size = 0;
        byte[]? keyMapData = null;

        _regionWalker.WalkRegionChain(fileData, fileLength, header, keyProvider,
            onRegion: (type, size, payload, offset) =>
            {
                if (type == RegionType.Region6)
                {
                    region6Offset = offset;
                    region6Size = size;
                    return;
                }

                if (payload != null)
                {
                    string fileName = type.GetDefaultFileName();
                    File.WriteAllBytes(Path.Combine(outputDir, fileName), payload);

                    if (type == RegionType.KeyMap)
                    {
                        keyMapData = payload;
                    }
                }
            });

        ExtractFilesFromRegion6(fileData, region6Offset, region6Size, keyMapData, outputDir, progress, maxDegreeOfParallelism, fileFilter);
    }

    private void UnpackCore(Stream stream, string outputDir, IProgress<NtpiExtractionProgress>? progress, int maxDegreeOfParallelism, Func<string, bool>? fileFilter)
    {
        var header = NtpiRegionWalker.ReadHeaderFromStream(stream);
        if (!header.IsValid())
            throw new InvalidFormatException(
                $"Invalid NTPI magic: expected 'NTPI', got '{header.GetMagicString()}'.");

        var keyProvider = new VersionKeyProvider(header.VersionMajor, header.VersionMinor, header.VersionPatch);

        long region6Offset = -1;
        long region6Size = 0;
        byte[]? keyMapData = null;

        _regionWalker.WalkRegionChainStreaming(stream, header, keyProvider,
            onRegion: (type, size, payload) =>
            {
                if (payload != null)
                {
                    string fileName = type.GetDefaultFileName();
                    File.WriteAllBytes(Path.Combine(outputDir, fileName), payload);

                    if (type == RegionType.KeyMap)
                    {
                        keyMapData = payload;
                    }
                }
            },
            onRegion6Offset: (offset, size) =>
            {
                region6Offset = offset;
                region6Size = size;
            });

        if (region6Offset < 0)
            return;

        string fileIndexPath = Path.Combine(outputDir, RegionType.FileIndex.GetDefaultFileName());
        if (!File.Exists(fileIndexPath))
            return;

        List<FileEntry> fileEntries;
        try
        {
            byte[] fileIndexBytes = File.ReadAllBytes(fileIndexPath);
            fileEntries = NtpiRegionWalker.ParseFileEntries(fileIndexBytes);
        }
        catch (System.Xml.XmlException ex)
        {
            throw new InvalidFormatException("Failed to parse FileIndex XML.", ex);
        }

        if (fileEntries.Count == 0)
            return;

        if (fileFilter != null)
        {
            fileEntries = fileEntries.Where(e => fileFilter(e.Name)).ToList();
            if (fileEntries.Count == 0)
                return;
        }

        if (keyMapData == null)
        {
            string keyMapPath = Path.Combine(outputDir, RegionType.KeyMap.GetDefaultFileName());
            if (File.Exists(keyMapPath))
                keyMapData = File.ReadAllBytes(keyMapPath);
        }

        if (keyMapData == null)
            return;

        var keyMapProvider = new KeyMapKeyProvider(keyMapData);

        string filesDir = Path.Combine(outputDir, "extracted_files");
        Directory.CreateDirectory(filesDir);

        int totalFiles = fileEntries.Count;

        // Read Region6 data once into memory for parallel extraction
        byte[] region6Data;
        stream.Position = region6Offset;
        int region6SizeInt = (int)region6Size;
        region6Data = ArrayPool<byte>.Shared.Rent(region6SizeInt);
        int completedFiles;
        try
        {
            NtpiStreamHelper.ReadExact(stream, region6Data, 0, region6SizeInt);

            completedFiles = ExtractFilesToDirectory(region6Data, 0, keyMapProvider, fileEntries, filesDir, progress, maxDegreeOfParallelism, totalFiles);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(region6Data);
        }

        progress?.Report(new NtpiExtractionProgress
        {
            TotalFiles = totalFiles,
            CompletedFiles = completedFiles,
            CurrentFileName = string.Empty
        });
    }

    private NtpiParsedFile ParseCore(byte[] fileData, int fileLength)
    {
        var header = NtpiRegionWalker.ValidateAndReadHeader(fileData);
        var keyProvider = new VersionKeyProvider(header.VersionMajor, header.VersionMinor, header.VersionPatch);

        var result = new NtpiParsedFile
        {
            Header = header
        };

        byte[]? region6Data = null;
        byte[]? keyMapData = null;
        List<FileEntry>? fileEntries = null;

        _regionWalker.WalkRegionChain(fileData, fileLength, header, keyProvider,
            onRegion: (type, _, payload, offset) =>
            {
                if (type == RegionType.Region6)
                {
                    int region6Length = fileLength - offset;
                    region6Data = new byte[region6Length];
                    Buffer.BlockCopy(fileData, offset, region6Data, 0, region6Length);
                    result.Regions[type] = region6Data;
                    return;
                }

                if (payload != null)
                    result.Regions[type] = payload;

                if (type == RegionType.FileIndex && payload != null)
                {
                    fileEntries = NtpiRegionWalker.ParseFileEntries(payload);
                }

                if (type == RegionType.KeyMap && payload != null)
                {
                    keyMapData = payload;
                }
            });

        if (fileEntries != null)
            result.FileEntries.AddRange(fileEntries);

        if (region6Data != null && keyMapData != null && fileEntries != null)
        {
            var keyMapProvider = new KeyMapKeyProvider(keyMapData);

            foreach (var entry in fileEntries)
            {
                byte[] extractedData = _fileExtractor.ExtractFileFromRegion6(region6Data, 0, keyMapProvider, entry);

                if (extractedData.Length != entry.OriginalLength)
                {
                    throw new InvalidFormatException(
                        $"Size mismatch for '{entry.Name}': expected {entry.OriginalLength} bytes, got {extractedData.Length} bytes.");
                }

                NtpiFileExtractor.VerifyFileHash(entry, extractedData);

                result.ExtractedFiles[entry.Name] = extractedData;
            }
        }

        return result;
    }

    private void ExtractFilesFromRegion6(byte[] fileData, long region6Offset, long region6Size, byte[]? keyMapData,
        string outputDir, IProgress<NtpiExtractionProgress>? progress, int maxDegreeOfParallelism, Func<string, bool>? fileFilter)
    {
        if (region6Offset < 0)
            return;

        string fileIndexPath = Path.Combine(outputDir, RegionType.FileIndex.GetDefaultFileName());
        if (!File.Exists(fileIndexPath))
            return;

        List<FileEntry> fileEntries;
        try
        {
            byte[] fileIndexBytes = File.ReadAllBytes(fileIndexPath);
            fileEntries = NtpiRegionWalker.ParseFileEntries(fileIndexBytes);
        }
        catch (System.Xml.XmlException ex)
        {
            throw new InvalidFormatException("Failed to parse FileIndex XML.", ex);
        }

        if (fileEntries.Count == 0)
            return;

        if (fileFilter != null)
        {
            fileEntries = fileEntries.Where(e => fileFilter(e.Name)).ToList();
            if (fileEntries.Count == 0)
                return;
        }

        if (keyMapData == null)
        {
            string keyMapPath = Path.Combine(outputDir, RegionType.KeyMap.GetDefaultFileName());
            if (File.Exists(keyMapPath))
                keyMapData = File.ReadAllBytes(keyMapPath);
        }

        if (keyMapData == null)
            return;

        var keyMapProvider = new KeyMapKeyProvider(keyMapData);

        string filesDir = Path.Combine(outputDir, "extracted_files");
        Directory.CreateDirectory(filesDir);

        int totalFiles = fileEntries.Count;

        int completedFiles = ExtractFilesToDirectory(fileData, (int)region6Offset, keyMapProvider, fileEntries, filesDir, progress, maxDegreeOfParallelism, totalFiles);

        progress?.Report(new NtpiExtractionProgress
        {
            TotalFiles = totalFiles,
            CompletedFiles = completedFiles,
            CurrentFileName = string.Empty
        });
    }

    private int ExtractFilesToDirectory(byte[] region6Data, int region6Offset, KeyMapKeyProvider keyMapProvider,
        List<FileEntry> fileEntries, string filesDir, IProgress<NtpiExtractionProgress>? progress,
        int maxDegreeOfParallelism, int totalFiles)
    {
        int completedFiles = 0;

        if (maxDegreeOfParallelism > 1 && totalFiles > 1)
        {
            var options = new ParallelOptions { MaxDegreeOfParallelism = maxDegreeOfParallelism };

            Parallel.For(0, fileEntries.Count, options, i =>
            {
                var entry = fileEntries[i];

                byte[] extractedData = _fileExtractor.ExtractFileFromRegion6(region6Data, region6Offset, keyMapProvider, entry);

                if (extractedData.Length != entry.OriginalLength)
                {
                    throw new InvalidFormatException(
                        $"Size mismatch for '{entry.Name}': expected {entry.OriginalLength} bytes, got {extractedData.Length} bytes.");
                }

                NtpiFileExtractor.VerifyFileHash(entry, extractedData);

                string outputPath = Path.Combine(filesDir, entry.Name);
                string? entryDir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(entryDir) && !Directory.Exists(entryDir))
                    Directory.CreateDirectory(entryDir);

                File.WriteAllBytes(outputPath, extractedData);

                int completed = Interlocked.Increment(ref completedFiles);

                progress?.Report(new NtpiExtractionProgress
                {
                    TotalFiles = totalFiles,
                    CompletedFiles = completed,
                    CurrentFileName = entry.Name
                });
            });
        }
        else
        {
            foreach (var entry in fileEntries)
            {
                byte[] extractedData = _fileExtractor.ExtractFileFromRegion6(region6Data, region6Offset, keyMapProvider, entry);

                if (extractedData.Length != entry.OriginalLength)
                {
                    throw new InvalidFormatException(
                        $"Size mismatch for '{entry.Name}': expected {entry.OriginalLength} bytes, got {extractedData.Length} bytes.");
                }

                NtpiFileExtractor.VerifyFileHash(entry, extractedData);

                string outputPath = Path.Combine(filesDir, entry.Name);
                string? entryDir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(entryDir) && !Directory.Exists(entryDir))
                    Directory.CreateDirectory(entryDir);

                File.WriteAllBytes(outputPath, extractedData);

                completedFiles++;

                progress?.Report(new NtpiExtractionProgress
                {
                    TotalFiles = totalFiles,
                    CompletedFiles = completedFiles,
                    CurrentFileName = entry.Name
                });
            }
        }

        return completedFiles;
    }

    private async Task<NtpiFileInfo> ReadInfoCoreAsync(Stream stream, CancellationToken cancellationToken)
    {
        var header = await NtpiRegionWalker.ReadHeaderFromStreamAsync(stream, cancellationToken).ConfigureAwait(false);
        if (!header.IsValid())
            throw new InvalidFormatException(
                $"Invalid NTPI magic: expected 'NTPI', got '{header.GetMagicString()}'.");

        var keyProvider = new VersionKeyProvider(header.VersionMajor, header.VersionMinor, header.VersionPatch);

        var result = new NtpiFileInfo
        {
            MajorVersion = header.VersionMajor,
            MinorVersion = header.VersionMinor,
            PatchVersion = header.VersionPatch
        };

        await _regionWalker.WalkRegionChainStreamingAsync(stream, header, keyProvider,
            onRegion: (type, size, payload) =>
            {
                result.Regions.Add((type, size));

                if (type == RegionType.FileIndex && payload != null)
                {
                    result.FileEntries.AddRange(NtpiRegionWalker.ParseFileEntries(payload));
                }
            },
            onRegion6Offset: (offset, size) =>
            {
                result.Regions.Add((RegionType.Region6, size));
            }, cancellationToken).ConfigureAwait(false);

        return result;
    }

    private async Task UnpackCoreAsync(Stream stream, string outputDir, IProgress<NtpiExtractionProgress>? progress, int maxDegreeOfParallelism, Func<string, bool>? fileFilter, CancellationToken cancellationToken)
    {
        var header = await NtpiRegionWalker.ReadHeaderFromStreamAsync(stream, cancellationToken).ConfigureAwait(false);
        if (!header.IsValid())
            throw new InvalidFormatException(
                $"Invalid NTPI magic: expected 'NTPI', got '{header.GetMagicString()}'.");

        var keyProvider = new VersionKeyProvider(header.VersionMajor, header.VersionMinor, header.VersionPatch);

        long region6Offset = -1;
        long region6Size = 0;
        byte[]? keyMapData = null;

        await _regionWalker.WalkRegionChainStreamingAsync(stream, header, keyProvider,
            onRegion: (type, size, payload) =>
            {
                if (payload != null)
                {
                    string fileName = type.GetDefaultFileName();
                    string filePath = Path.Combine(outputDir, fileName);
                    File.WriteAllBytes(filePath, payload);

                    if (type == RegionType.KeyMap)
                    {
                        keyMapData = payload;
                    }
                }
            },
            onRegion6Offset: (offset, size) =>
            {
                region6Offset = offset;
                region6Size = size;
            }, cancellationToken).ConfigureAwait(false);

        if (region6Offset < 0)
            return;

        string fileIndexPath = Path.Combine(outputDir, RegionType.FileIndex.GetDefaultFileName());
        if (!File.Exists(fileIndexPath))
            return;

        List<FileEntry> fileEntries;
        try
        {
            byte[] fileIndexBytes = File.ReadAllBytes(fileIndexPath);
            fileEntries = NtpiRegionWalker.ParseFileEntries(fileIndexBytes);
        }
        catch (System.Xml.XmlException ex)
        {
            throw new InvalidFormatException("Failed to parse FileIndex XML.", ex);
        }

        if (fileEntries.Count == 0)
            return;

        if (fileFilter != null)
        {
            fileEntries = fileEntries.Where(e => fileFilter(e.Name)).ToList();
            if (fileEntries.Count == 0)
                return;
        }

        if (keyMapData == null)
        {
            string keyMapPath = Path.Combine(outputDir, RegionType.KeyMap.GetDefaultFileName());
            if (File.Exists(keyMapPath))
                keyMapData = File.ReadAllBytes(keyMapPath);
        }

        if (keyMapData == null)
            return;

        var keyMapProvider = new KeyMapKeyProvider(keyMapData);

        string filesDir = Path.Combine(outputDir, "extracted_files");
        Directory.CreateDirectory(filesDir);

        int totalFiles = fileEntries.Count;
        int completedFiles = 0;

        byte[] region6Data;
        stream.Position = region6Offset;
        int region6SizeInt = (int)region6Size;
        region6Data = ArrayPool<byte>.Shared.Rent(region6SizeInt);
        try
        {
            await NtpiStreamHelper.ReadExactAsync(stream, region6Data, 0, region6SizeInt, cancellationToken).ConfigureAwait(false);

            if (maxDegreeOfParallelism > 1 && totalFiles > 1)
            {
                var options = new ParallelOptions
                {
                    MaxDegreeOfParallelism = maxDegreeOfParallelism,
                    CancellationToken = cancellationToken
                };

                Parallel.For(0, fileEntries.Count, options, i =>
                {
                    var entry = fileEntries[i];

                    byte[] extractedData = _fileExtractor.ExtractFileFromRegion6(region6Data, 0, keyMapProvider, entry);

                    if (extractedData.Length != entry.OriginalLength)
                    {
                        throw new InvalidFormatException(
                            $"Size mismatch for '{entry.Name}': expected {entry.OriginalLength} bytes, got {extractedData.Length} bytes.");
                    }

                    NtpiFileExtractor.VerifyFileHash(entry, extractedData);

                    string outputPath = Path.Combine(filesDir, entry.Name);
                    string? entryDir = Path.GetDirectoryName(outputPath);
                    if (!string.IsNullOrEmpty(entryDir) && !Directory.Exists(entryDir))
                        Directory.CreateDirectory(entryDir);

                    File.WriteAllBytes(outputPath, extractedData);

                    int completed = Interlocked.Increment(ref completedFiles);

                    progress?.Report(new NtpiExtractionProgress
                    {
                        TotalFiles = totalFiles,
                        CompletedFiles = completed,
                        CurrentFileName = entry.Name
                    });
                });
            }
            else
            {
                foreach (var entry in fileEntries)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    byte[] extractedData = _fileExtractor.ExtractFileFromRegion6(region6Data, 0, keyMapProvider, entry);

                    if (extractedData.Length != entry.OriginalLength)
                    {
                        throw new InvalidFormatException(
                            $"Size mismatch for '{entry.Name}': expected {entry.OriginalLength} bytes, got {extractedData.Length} bytes.");
                    }

                    NtpiFileExtractor.VerifyFileHash(entry, extractedData);

                    string outputPath = Path.Combine(filesDir, entry.Name);
                    string? entryDir = Path.GetDirectoryName(outputPath);
                    if (!string.IsNullOrEmpty(entryDir) && !Directory.Exists(entryDir))
                        Directory.CreateDirectory(entryDir);

                    File.WriteAllBytes(outputPath, extractedData);

                    completedFiles++;

                    progress?.Report(new NtpiExtractionProgress
                    {
                        TotalFiles = totalFiles,
                        CompletedFiles = completedFiles,
                        CurrentFileName = entry.Name
                    });
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(region6Data);
        }

        progress?.Report(new NtpiExtractionProgress
        {
            TotalFiles = totalFiles,
            CompletedFiles = completedFiles,
            CurrentFileName = string.Empty
        });
    }

    /// <summary>
    /// <para>如果当前实例已被释放，则抛出 <see cref="ObjectDisposedException"/>。</para>
    /// Throws <see cref="ObjectDisposedException"/> if the current instance has been disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">
    /// <para>对象已被释放。</para>
    /// The object has been disposed.
    /// </exception>
    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(NtpiReader));
    }
}
