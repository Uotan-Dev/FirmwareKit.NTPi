using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using FirmwareKit.NTPi.Compression;
using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Helpers;
using FirmwareKit.NTPi.Models;
using System.Buffers;
using System.Security.Cryptography;
using System.Text;

namespace FirmwareKit.NTPi.Benchmarks;

/// <summary>
/// <para>NTPI 类库性能基准测试配置。</para>
/// Performance benchmark configuration for the NTPI class library.
/// </summary>
public class BenchmarkConfig : ManualConfig
{
    /// <summary>
    /// <para>初始化基准测试配置。</para>
    /// Initializes the benchmark configuration.
    /// </summary>
    public BenchmarkConfig()
    {
        AddJob(Job.ShortRun
            .WithWarmupCount(3)
            .WithIterationCount(10));

        AddColumn(StatisticColumn.P95);
        AddColumn(StatisticColumn.StdDev);

        AddDiagnoser(BenchmarkDotNet.Diagnosers.MemoryDiagnoser.Default);
    }
}

/// <summary>
/// <para>NTPI 读取操作性能基准测试。</para>
/// Performance benchmarks for NTPI read operations.
/// </summary>
[Config(typeof(BenchmarkConfig))]
[MemoryDiagnoser]
[RankColumn]
public class NtpiReaderBenchmarks
{
    private string _testFilePath = null!;
    private string _tempDir = null!;

    /// <summary>
    /// <para>测试文件数量。</para>
    /// Number of test files.
    /// </summary>
    [Params(5, 20, 50)]
    public int FileCount { get; set; }

    /// <summary>
    /// <para>全局初始化，创建测试 NTPI 文件。</para>
    /// Global setup, creates test NTPI files.
    /// </summary>
    [GlobalSetup]
    public void GlobalSetup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"NTPi_Bench_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        var files = new Dictionary<string, byte[]>();
        var rng = RandomNumberGenerator.Create();

        for (int i = 0; i < FileCount; i++)
        {
            byte[] sizeBytes = new byte[4];
            rng.GetBytes(sizeBytes);
            int size = 256 + (int)(BitConverter.ToUInt32(sizeBytes, 0) % 2048);
            byte[] data = new byte[size];
            rng.GetBytes(data);
            files[$"bench_file_{i}.bin"] = data;
        }

        var entries = files.Keys.Select(name => new FileEntry { Name = name }).ToList();
        _testFilePath = Path.Combine(_tempDir, "benchmark.ntpi");

        using var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
        writer.PackFromEntries(entries, files, _testFilePath);
    }

    /// <summary>
    /// <para>全局清理，删除临时文件。</para>
    /// Global cleanup, deletes temporary files.
    /// </summary>
    [GlobalCleanup]
    public void GlobalCleanup()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, true);
        }
    }

    /// <summary>
    /// <para>基准测试：读取 NTPI 文件信息。</para>
    /// Benchmark: Read NTPI file information.
    /// </summary>
    [Benchmark(Description = "ReadInfo")]
    public NtpiFileInfo ReadInfo()
    {
        using var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
        return reader.ReadInfo(_testFilePath);
    }

    /// <summary>
    /// <para>基准测试：异步读取 NTPI 文件信息。</para>
    /// Benchmark: Read NTPI file information asynchronously.
    /// </summary>
    [Benchmark(Description = "ReadInfoAsync")]
    public Task<NtpiFileInfo> ReadInfoAsync()
    {
        using var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
        return reader.ReadInfoAsync(_testFilePath);
    }

    /// <summary>
    /// <para>基准测试：解包 NTPI 文件（顺序）。</para>
    /// Benchmark: Unpack NTPI file (sequential).
    /// </summary>
    [Benchmark(Description = "Unpack_Sequential")]
    public void UnpackSequential()
    {
        string outputDir = Path.Combine(_tempDir, $"unpack_seq_{Guid.NewGuid():N}");
        try
        {
            using var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
            reader.Unpack(_testFilePath, outputDir, maxDegreeOfParallelism: 1);
        }
        finally
        {
            if (Directory.Exists(outputDir))
                Directory.Delete(outputDir, true);
        }
    }

    /// <summary>
    /// <para>基准测试：解包 NTPI 文件（并行）。</para>
    /// Benchmark: Unpack NTPI file (parallel).
    /// </summary>
    [Benchmark(Description = "Unpack_Parallel")]
    public void UnpackParallel()
    {
        string outputDir = Path.Combine(_tempDir, $"unpack_par_{Guid.NewGuid():N}");
        try
        {
            using var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
            reader.Unpack(_testFilePath, outputDir, maxDegreeOfParallelism: Environment.ProcessorCount);
        }
        finally
        {
            if (Directory.Exists(outputDir))
                Directory.Delete(outputDir, true);
        }
    }

    /// <summary>
    /// <para>基准测试：解析 NTPI 文件到内存。</para>
    /// Benchmark: Parse NTPI file into memory.
    /// </summary>
    [Benchmark(Description = "Parse")]
    public NtpiParsedFile Parse()
    {
        using var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
        return reader.Parse(_testFilePath);
    }
}

/// <summary>
/// <para>NTPI 写入操作性能基准测试。</para>
/// Performance benchmarks for NTPI write operations.
/// </summary>
[Config(typeof(BenchmarkConfig))]
[MemoryDiagnoser]
[RankColumn]
public class NtpiWriterBenchmarks
{
    private string _tempDir = null!;
    private Dictionary<string, byte[]> _testFiles = null!;
    private List<FileEntry> _testEntries = null!;

    /// <summary>
    /// <para>测试文件数量。</para>
    /// Number of test files.
    /// </summary>
    [Params(5, 20, 50)]
    public int FileCount { get; set; }

    /// <summary>
    /// <para>全局初始化。</para>
    /// Global setup.
    /// </summary>
    [GlobalSetup]
    public void GlobalSetup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"NTPi_WriteBench_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        _testFiles = new Dictionary<string, byte[]>();
        _testEntries = new List<FileEntry>();
        var rng = RandomNumberGenerator.Create();

        for (int i = 0; i < FileCount; i++)
        {
            byte[] sizeBytes = new byte[4];
            rng.GetBytes(sizeBytes);
            int size = 256 + (int)(BitConverter.ToUInt32(sizeBytes, 0) % 2048);
            byte[] data = new byte[size];
            rng.GetBytes(data);
            string name = $"bench_file_{i}.bin";
            _testFiles[name] = data;
            _testEntries.Add(new FileEntry { Name = name });
        }
    }

    /// <summary>
    /// <para>全局清理。</para>
    /// Global cleanup.
    /// </summary>
    [GlobalCleanup]
    public void GlobalCleanup()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, true);
        }
    }

    /// <summary>
    /// <para>基准测试：打包 NTPI 文件。</para>
    /// Benchmark: Pack NTPI file.
    /// </summary>
    [Benchmark(Description = "PackFromEntries")]
    public void PackFromEntries()
    {
        string outputPath = Path.Combine(_tempDir, $"pack_{Guid.NewGuid():N}.ntpi");
        using var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
        writer.PackFromEntries(_testEntries, _testFiles, outputPath);
    }
}

/// <summary>
/// <para>SHA-256 哈希计算性能基准测试，对比优化前后的实现。</para>
/// Performance benchmarks for SHA-256 hash computation, comparing pre- and post-optimization implementations.
/// </summary>
[Config(typeof(BenchmarkConfig))]
[MemoryDiagnoser]
[RankColumn]
public class Sha256Benchmarks
{
    private byte[] _testData = null!;

    /// <summary>
    /// <para>测试数据大小。</para>
    /// Test data size.
    /// </summary>
    [Params(1024, 8192, 65536)]
    public int DataSize { get; set; }

    /// <summary>
    /// <para>全局初始化。</para>
    /// Global setup.
    /// </summary>
    [GlobalSetup]
    public void GlobalSetup()
    {
        _testData = new byte[DataSize];
        RandomNumberGenerator.Fill(_testData);
    }

    /// <summary>
    /// <para>基准测试：优化后的 Span-based SHA256 计算。</para>
    /// Benchmark: Optimized Span-based SHA256 computation.
    /// </summary>
    [Benchmark(Description = "SHA256_Span_Optimized")]
    public string Sha256SpanOptimized()
    {
        return StructHelper.ComputeSha256Hex(_testData);
    }

    /// <summary>
    /// <para>基准测试：传统 SHA256 计算（BitConverter + Replace）。</para>
    /// Benchmark: Traditional SHA256 computation (BitConverter + Replace).
    /// </summary>
    [Benchmark(Description = "SHA256_Traditional")]
    public string Sha256Traditional()
    {
        using var sha256 = SHA256.Create();
        byte[] hash = sha256.ComputeHash(_testData);
        return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
    }
}

/// <summary>
/// <para>结构体序列化性能基准测试，对比 Marshal 和 Span-based 实现。</para>
/// Performance benchmarks for struct serialization, comparing Marshal and Span-based implementations.
/// </summary>
[Config(typeof(BenchmarkConfig))]
[MemoryDiagnoser]
[RankColumn]
public class StructSerializationBenchmarks
{
    private NtpiHeader _testHeader;
    private NtEncodeHeader _testEncodeHeader;

    /// <summary>
    /// <para>全局初始化。</para>
    /// Global setup.
    /// </summary>
    [GlobalSetup]
    public void GlobalSetup()
    {
        _testHeader = new NtpiHeader
        {
            Magic = Encoding.ASCII.GetBytes("NTPI"),
            Padding = 0,
            VersionMajor = 1,
            VersionMinor = 3,
            VersionPatch = 0,
            FirstRegionHeader = new RegionHeader { RegionType = 1, RegionSize = 4096 }
        };

        _testEncodeHeader = new NtEncodeHeader
        {
            Magic = Encoding.ASCII.GetBytes("NTENCODE"),
            PrimaryType = 1,
            CompressSubtype = 1,
            EncryptSubtype = 1,
            Padding = 0,
            ProcessedSize = 1024,
            OriginalSize = 2048,
            Key = new byte[32],
            Iv = new byte[32],
            KeySize = 32,
            IvSize = 16
        };
    }

    /// <summary>
    /// <para>基准测试：Span-based NtpiHeader 写入。</para>
    /// Benchmark: Span-based NtpiHeader write.
    /// </summary>
    [Benchmark(Description = "WriteHeader_Span")]
    public byte[] WriteHeaderSpan()
    {
        byte[] buffer = new byte[48];
        StructHelper.WriteNtpiHeader(_testHeader, buffer);
        return buffer;
    }

    /// <summary>
    /// <para>基准测试：Marshal-based NtpiHeader 写入。</para>
    /// Benchmark: Marshal-based NtpiHeader write.
    /// </summary>
    [Benchmark(Description = "WriteHeader_Marshal")]
    public byte[] WriteHeaderMarshal()
    {
        int size = System.Runtime.InteropServices.Marshal.SizeOf<NtpiHeader>();
        IntPtr ptr = System.Runtime.InteropServices.Marshal.AllocHGlobal(size);
        try
        {
            System.Runtime.InteropServices.Marshal.StructureToPtr(_testHeader, ptr, false);
            byte[] bytes = new byte[size];
            System.Runtime.InteropServices.Marshal.Copy(ptr, bytes, 0, size);
            return bytes;
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(ptr);
        }
    }

    /// <summary>
    /// <para>基准测试：Span-based NtEncodeHeader 写入。</para>
    /// Benchmark: Span-based NtEncodeHeader write.
    /// </summary>
    [Benchmark(Description = "WriteEncodeHeader_Span")]
    public byte[] WriteEncodeHeaderSpan()
    {
        byte[] buffer = new byte[112];
        StructHelper.WriteNtEncodeHeader(_testEncodeHeader, buffer);
        return buffer;
    }

    /// <summary>
    /// <para>基准测试：Marshal-based NtEncodeHeader 写入。</para>
    /// Benchmark: Marshal-based NtEncodeHeader write.
    /// </summary>
    [Benchmark(Description = "WriteEncodeHeader_Marshal")]
    public byte[] WriteEncodeHeaderMarshal()
    {
        int size = System.Runtime.InteropServices.Marshal.SizeOf<NtEncodeHeader>();
        IntPtr ptr = System.Runtime.InteropServices.Marshal.AllocHGlobal(size);
        try
        {
            System.Runtime.InteropServices.Marshal.StructureToPtr(_testEncodeHeader, ptr, false);
            byte[] bytes = new byte[size];
            System.Runtime.InteropServices.Marshal.Copy(ptr, bytes, 0, size);
            return bytes;
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(ptr);
        }
    }

    /// <summary>
    /// <para>基准测试：Span-based NtpiHeader 读取。</para>
    /// Benchmark: Span-based NtpiHeader read.
    /// </summary>
    [Benchmark(Description = "ReadHeader_Span")]
    public NtpiHeader ReadHeaderSpan()
    {
        byte[] buffer = new byte[48];
        StructHelper.WriteNtpiHeader(_testHeader, buffer);
        return StructHelper.ReadNtpiHeader(buffer);
    }

    /// <summary>
    /// <para>基准测试：Span-based NtEncodeHeader 读取。</para>
    /// Benchmark: Span-based NtEncodeHeader read.
    /// </summary>
    [Benchmark(Description = "ReadEncodeHeader_Span")]
    public NtEncodeHeader ReadEncodeHeaderSpan()
    {
        byte[] buffer = new byte[112];
        StructHelper.WriteNtEncodeHeader(_testEncodeHeader, buffer);
        return StructHelper.ReadNtEncodeHeader(buffer);
    }
}

/// <summary>
/// <para>IO 操作性能基准测试，对比同步和异步文件读写。</para>
/// IO performance benchmarks comparing synchronous and asynchronous file read/write.
/// </summary>
[Config(typeof(BenchmarkConfig))]
[MemoryDiagnoser]
[RankColumn]
public class IoBenchmarks
{
    private string _tempDir = null!;
    private string _testFilePath = null!;
    private string _testNtpiPath = null!;
    private Dictionary<string, byte[]> _testFiles = null!;
    private List<FileEntry> _testEntries = null!;
    private byte[] _largeFileData = null!;

    /// <summary>
    /// <para>测试数据大小。</para>
    /// Test data size.
    /// </summary>
    [Params(4096, 65536, 524288)]
    public int DataSize { get; set; }

    /// <summary>
    /// <para>全局初始化。</para>
    /// Global setup.
    /// </summary>
    [GlobalSetup]
    public void GlobalSetup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"NTPi_IoBench_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        _largeFileData = new byte[DataSize];
        RandomNumberGenerator.Fill(_largeFileData);

        _testFilePath = Path.Combine(_tempDir, "large_test.bin");
        File.WriteAllBytes(_testFilePath, _largeFileData);

        _testFiles = new Dictionary<string, byte[]> { ["test.bin"] = _largeFileData };
        _testEntries = new List<FileEntry> { new FileEntry { Name = "test.bin" } };
        _testNtpiPath = Path.Combine(_tempDir, "io_test.ntpi");

        using var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
        writer.PackFromEntries(_testEntries, _testFiles, _testNtpiPath);
    }

    /// <summary>
    /// <para>全局清理。</para>
    /// Global cleanup.
    /// </summary>
    [GlobalCleanup]
    public void GlobalCleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    /// <summary>
    /// <para>基准测试：同步读取文件信息。</para>
    /// Benchmark: Read file info synchronously.
    /// </summary>
    [Benchmark(Description = "ReadInfo_Sync")]
    public NtpiFileInfo ReadInfoSync()
    {
        using var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
        return reader.ReadInfo(_testNtpiPath);
    }

    /// <summary>
    /// <para>基准测试：异步读取文件信息。</para>
    /// Benchmark: Read file info asynchronously.
    /// </summary>
    [Benchmark(Description = "ReadInfo_Async")]
    public Task<NtpiFileInfo> ReadInfoAsync()
    {
        using var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
        return reader.ReadInfoAsync(_testNtpiPath);
    }

    /// <summary>
    /// <para>基准测试：同步打包文件。</para>
    /// Benchmark: Pack files synchronously.
    /// </summary>
    [Benchmark(Description = "Pack_Sync")]
    public void PackSync()
    {
        string outputPath = Path.Combine(_tempDir, $"pack_sync_{Guid.NewGuid():N}.ntpi");
        using var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
        writer.PackFromEntries(_testEntries, _testFiles, outputPath);
    }

    /// <summary>
    /// <para>基准测试：异步打包文件。</para>
    /// Benchmark: Pack files asynchronously.
    /// </summary>
    [Benchmark(Description = "Pack_Async")]
    public Task PackAsync()
    {
        string inputDir = Path.Combine(_tempDir, $"pack_input_{Guid.NewGuid():N}");
        Directory.CreateDirectory(inputDir);
        File.WriteAllBytes(Path.Combine(inputDir, "test.bin"), _largeFileData);
        string outputPath = Path.Combine(_tempDir, $"pack_async_{Guid.NewGuid():N}.ntpi");

        using var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
        return writer.PackAsync(inputDir, outputPath);
    }
}

/// <summary>
/// <para>内存分配性能基准测试，对比 ArrayPool 和 new 分配。</para>
/// Memory allocation benchmarks comparing ArrayPool vs new allocation.
/// </summary>
[Config(typeof(BenchmarkConfig))]
[MemoryDiagnoser]
[RankColumn]
public class MemoryBenchmarks
{
    private byte[] _keyMap = null!;
    private KeyMapKeyProvider _keyMapProvider = null!;

    /// <summary>
    /// <para>全局初始化。</para>
    /// Global setup.
    /// </summary>
    [GlobalSetup]
    public void GlobalSetup()
    {
        _keyMap = new byte[1024];
        RandomNumberGenerator.Fill(_keyMap);
        _keyMapProvider = new KeyMapKeyProvider(_keyMap);
    }

    /// <summary>
    /// <para>基准测试：GetKey 返回新数组。</para>
    /// Benchmark: GetKey returning new array.
    /// </summary>
    [Benchmark(Description = "GetKey_NewArray")]
    public byte[] GetKeyNewArray()
    {
        return _keyMapProvider.GetKey(0, 0);
    }

    /// <summary>
    /// <para>基准测试：GetKey 写入调用方缓冲区。</para>
    /// Benchmark: GetKey writing to caller-provided buffer.
    /// </summary>
    [Benchmark(Description = "GetKey_ReuseBuffer")]
    public byte[] GetKeyReuseBuffer()
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(32);
        try
        {
            _keyMapProvider.GetKey(0, 0, buffer);
            return buffer;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// <para>基准测试：多次 GetKey 使用新数组（模拟循环场景）。</para>
    /// Benchmark: Multiple GetKey calls with new arrays (simulating loop scenario).
    /// </summary>
    [Benchmark(Description = "GetKey_Loop_NewArray")]
    public int GetKeyLoopNewArray()
    {
        int total = 0;
        for (int i = 0; i < 100; i++)
        {
            byte[] key = _keyMapProvider.GetKey(i, 0);
            total += key.Length;
        }
        return total;
    }

    /// <summary>
    /// <para>基准测试：多次 GetKey 复用缓冲区（模拟循环场景）。</para>
    /// Benchmark: Multiple GetKey calls reusing buffer (simulating loop scenario).
    /// </summary>
    [Benchmark(Description = "GetKey_Loop_ReuseBuffer")]
    public int GetKeyLoopReuseBuffer()
    {
        int total = 0;
        byte[] buffer = ArrayPool<byte>.Shared.Rent(32);
        try
        {
            for (int i = 0; i < 100; i++)
            {
                _keyMapProvider.GetKey(i, 0, buffer);
                total += buffer.Length;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
        return total;
    }
}

/// <summary>
/// <para>CPU 密集型操作性能基准测试，对比并行和顺序处理。</para>
/// CPU-intensive operation benchmarks comparing parallel vs sequential processing.
/// </summary>
[Config(typeof(BenchmarkConfig))]
[MemoryDiagnoser]
[RankColumn]
public class CpuBenchmarks
{
    private string _tempDir = null!;
    private string _testNtpiPath = null!;
    private Dictionary<string, byte[]> _testFiles = null!;
    private List<FileEntry> _testEntries = null!;
    private byte[] _compressData = null!;

    /// <summary>
    /// <para>全局初始化。</para>
    /// Global setup.
    /// </summary>
    [GlobalSetup]
    public void GlobalSetup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"NTPi_CpuBench_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        var rng = RandomNumberGenerator.Create();
        _testFiles = new Dictionary<string, byte[]>();
        _testEntries = new List<FileEntry>();

        for (int i = 0; i < 20; i++)
        {
            byte[] data = new byte[4096];
            rng.GetBytes(data);
            _testFiles[$"file_{i}.bin"] = data;
            _testEntries.Add(new FileEntry { Name = $"file_{i}.bin" });
        }

        _testNtpiPath = Path.Combine(_tempDir, "cpu_test.ntpi");
        using var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
        writer.PackFromEntries(_testEntries, _testFiles, _testNtpiPath);

        _compressData = new byte[8192];
        rng.GetBytes(_compressData);
    }

    /// <summary>
    /// <para>全局清理。</para>
    /// Global cleanup.
    /// </summary>
    [GlobalCleanup]
    public void GlobalCleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    /// <summary>
    /// <para>基准测试：顺序解包。</para>
    /// Benchmark: Sequential unpack.
    /// </summary>
    [Benchmark(Description = "Unpack_Sequential")]
    public void UnpackSequential()
    {
        string outputDir = Path.Combine(_tempDir, $"cpu_seq_{Guid.NewGuid():N}");
        try
        {
            using var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
            reader.Unpack(_testNtpiPath, outputDir, maxDegreeOfParallelism: 1);
        }
        finally
        {
            if (Directory.Exists(outputDir))
                Directory.Delete(outputDir, true);
        }
    }

    /// <summary>
    /// <para>基准测试：并行解包。</para>
    /// Benchmark: Parallel unpack.
    /// </summary>
    [Benchmark(Description = "Unpack_Parallel")]
    public void UnpackParallel()
    {
        string outputDir = Path.Combine(_tempDir, $"cpu_par_{Guid.NewGuid():N}");
        try
        {
            using var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
            reader.Unpack(_testNtpiPath, outputDir, maxDegreeOfParallelism: Environment.ProcessorCount);
        }
        finally
        {
            if (Directory.Exists(outputDir))
                Directory.Delete(outputDir, true);
        }
    }

    /// <summary>
    /// <para>基准测试：LZMA 压缩。</para>
    /// Benchmark: LZMA compression.
    /// </summary>
    [Benchmark(Description = "Lzma_Compress")]
    public byte[] LzmaCompress()
    {
        var compressor = new Lzma2Compressor();
        return compressor.Compress(_compressData, (ulong)_compressData.Length);
    }

    /// <summary>
    /// <para>基准测试：LZMA 解压。</para>
    /// Benchmark: LZMA decompression.
    /// </summary>
    [Benchmark(Description = "Lzma_Decompress")]
    public byte[] LzmaDecompress()
    {
        var compressor = new Lzma2Compressor();
        byte[] compressed = compressor.Compress(_compressData, (ulong)_compressData.Length);
        return compressor.Decompress(compressed);
    }

    /// <summary>
    /// <para>基准测试：AES 加密。</para>
    /// Benchmark: AES encryption.
    /// </summary>
    [Benchmark(Description = "Aes_Encrypt")]
    public byte[] AesEncrypt()
    {
        var crypto = new AesCbcCryptoProvider();
        byte[] key = new byte[32];
        byte[] iv = new byte[32];
        RandomNumberGenerator.Fill(key);
        RandomNumberGenerator.Fill(iv);
        return crypto.Encrypt(_compressData, key, iv);
    }

    /// <summary>
    /// <para>基准测试：AES 解密。</para>
    /// Benchmark: AES decryption.
    /// </summary>
    [Benchmark(Description = "Aes_Decrypt")]
    public byte[] AesDecrypt()
    {
        var crypto = new AesCbcCryptoProvider();
        byte[] key = new byte[32];
        byte[] iv = new byte[32];
        RandomNumberGenerator.Fill(key);
        RandomNumberGenerator.Fill(iv);
        byte[] encrypted = crypto.Encrypt(_compressData, key, iv);
        return crypto.Decrypt(encrypted, key, iv);
    }
}

/// <summary>
/// <para>基准测试程序入口点。</para>
/// Entry point for the benchmark program.
/// </summary>
internal static class Program
{
    /// <summary>
    /// <para>主入口点，运行所有基准测试。</para>
    /// Main entry point, runs all benchmarks.
    /// </summary>
    private static void Main(string[] args)
    {
        var summary = BenchmarkRunner.Run<NtpiReaderBenchmarks>(args: args);
        var summary2 = BenchmarkRunner.Run<NtpiWriterBenchmarks>(args: args);
        var summary3 = BenchmarkRunner.Run<Sha256Benchmarks>(args: args);
        var summary4 = BenchmarkRunner.Run<StructSerializationBenchmarks>(args: args);
        var summary5 = BenchmarkRunner.Run<IoBenchmarks>(args: args);
        var summary6 = BenchmarkRunner.Run<MemoryBenchmarks>(args: args);
        var summary7 = BenchmarkRunner.Run<CpuBenchmarks>(args: args);
    }
}
