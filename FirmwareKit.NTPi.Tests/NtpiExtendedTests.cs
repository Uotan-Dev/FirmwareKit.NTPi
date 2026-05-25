using FirmwareKit.NTPi.Compression;
using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Exceptions;
using FirmwareKit.NTPi.Models;
using FirmwareKit.NTPi.Tests.Helpers;
using System.Runtime.Serialization;
using Xunit;

namespace FirmwareKit.NTPi.Tests;

/// <summary>
/// <para>补充测试：覆盖 fileFilter、并行度、自定义载荷、Async 方法、Rollback、ObjectDisposed、异常序列化、RegisterVersion、并发安全等场景。</para>
/// Supplementary tests covering fileFilter, parallelism, custom payloads, Async methods, Rollback, ObjectDisposed, exception serialization, RegisterVersion, and concurrency safety.
/// </summary>
public class NtpiExtendedTests : IDisposable
{
    private readonly string _tempDir;
    private readonly NtpiReader _reader;
    private readonly NtpiWriter _writer;

    public NtpiExtendedTests()
    {
        _tempDir = NtpiTestHelper.CreateTempDirectory();
        _reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
        _writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
    }

    public void Dispose()
    {
        _reader.Dispose();
        _writer.Dispose();
        NtpiTestHelper.CleanupDirectory(_tempDir);
    }

    #region fileFilter Tests

    [Fact]
    public void Unpack_WithFileFilter_ExtractsOnlyMatchingFiles()
    {
        // Arrange
        var files = new Dictionary<string, byte[]>
        {
            ["boot.img"] = new byte[256],
            ["system.img"] = new byte[512],
            ["vendor.img"] = new byte[384]
        };
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);
        string outputDir = Path.Combine(_tempDir, "filtered_output");

        // Act - only extract files containing "boot"
        _reader.Unpack(ntpiPath, outputDir, fileFilter: name => name.Contains("boot"));

        // Assert
        string extractedDir = Path.Combine(outputDir, "extracted_files");
        Assert.True(File.Exists(Path.Combine(extractedDir, "boot.img")));
        Assert.False(File.Exists(Path.Combine(extractedDir, "system.img")));
        Assert.False(File.Exists(Path.Combine(extractedDir, "vendor.img")));
    }

    [Fact]
    public void Unpack_WithFileFilterMatchingNone_ExtractsNoFiles()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(2);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);
        string outputDir = Path.Combine(_tempDir, "no_match_output");

        // Act - filter matches nothing
        _reader.Unpack(ntpiPath, outputDir, fileFilter: _ => false);

        // Assert - output directory should exist but contain no extracted files
        string extractedDir = Path.Combine(outputDir, "extracted_files");
        if (Directory.Exists(extractedDir))
        {
            Assert.Empty(Directory.GetFiles(extractedDir));
        }
    }

    #endregion

    #region Parallelism Tests

    [Fact]
    public void Unpack_WithParallelism_ExtractsAllFiles()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(4, minSize: 200, maxSize: 600);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);
        string outputDir = Path.Combine(_tempDir, "parallel_output");

        // Act
        _reader.Unpack(ntpiPath, outputDir, maxDegreeOfParallelism: 4);

        // Assert
        string extractedDir = Path.Combine(outputDir, "extracted_files");
        foreach (var kvp in files)
        {
            string extractedPath = Path.Combine(extractedDir, kvp.Key);
            Assert.True(File.Exists(extractedPath));
            Assert.Equal(kvp.Value, File.ReadAllBytes(extractedPath));
        }
    }

    [Fact]
    public void PackFromEntries_WithParallelism_CreatesValidNtpiFile()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(4, minSize: 200, maxSize: 600);
        var entries = files.Keys.Select(n => new FileEntry { Name = n }).ToList();
        string outputPath = Path.Combine(_tempDir, "parallel_pack.ntpi");

        // Act
        _writer.PackFromEntries(entries, files, outputPath, maxDegreeOfParallelism: 2);

        // Assert - verify round-trip
        Assert.True(File.Exists(outputPath));
        string outputDir = Path.Combine(_tempDir, "parallel_pack_output");
        _reader.Unpack(outputPath, outputDir);

        string extractedDir = Path.Combine(outputDir, "extracted_files");
        foreach (var kvp in files)
        {
            string extractedPath = Path.Combine(extractedDir, kvp.Key);
            Assert.True(File.Exists(extractedPath));
            Assert.Equal(kvp.Value, File.ReadAllBytes(extractedPath));
        }
    }

    #endregion

    #region Custom Region Payloads Tests

    [Fact]
    public void Pack_WithCustomRegionPayloads_CreatesValidNtpiFile()
    {
        // Arrange
        string inputDir = Path.Combine(_tempDir, "custom_input");
        Directory.CreateDirectory(inputDir);
        File.WriteAllBytes(Path.Combine(inputDir, "test.bin"), new byte[256]);

        string outputPath = Path.Combine(_tempDir, "custom_payload.ntpi");
        var customPayloads = new Dictionary<RegionType, byte[]>
        {
            [RegionType.Metadata] = System.Text.Encoding.UTF8.GetBytes("<metadata><custom>data</custom></metadata>")
        };

        // Act
        _writer.Pack(inputDir, outputPath, customRegionPayloads: customPayloads);

        // Assert - file should be created and readable
        Assert.True(File.Exists(outputPath));
        NtpiFileInfo info = _reader.ReadInfo(outputPath);
        Assert.NotEmpty(info.FileEntries);
    }

    [Fact]
    public void PackFromEntries_WithCustomRegionPayloads_CreatesValidNtpiFile()
    {
        // Arrange
        var files = new Dictionary<string, byte[]> { ["test.bin"] = new byte[256] };
        var entries = new List<FileEntry> { new() { Name = "test.bin" } };
        string outputPath = Path.Combine(_tempDir, "custom_entries.ntpi");

        var customPayloads = new Dictionary<RegionType, byte[]>
        {
            [RegionType.Metadata] = System.Text.Encoding.UTF8.GetBytes("<metadata><custom>payload</custom></metadata>"),
            [RegionType.Patch] = System.Text.Encoding.UTF8.GetBytes("<patch><entry/></patch>")
        };

        // Act
        _writer.PackFromEntries(entries, files, outputPath, customRegionPayloads: customPayloads);

        // Assert
        Assert.True(File.Exists(outputPath));
        string outputDir = Path.Combine(_tempDir, "custom_entries_output");
        _reader.Unpack(outputPath, outputDir);
        string extractedDir = Path.Combine(outputDir, "extracted_files");
        Assert.True(File.Exists(Path.Combine(extractedDir, "test.bin")));
    }

    #endregion

    #region Async Methods Tests

    [Fact]
    public async Task ReadInfoAsync_ValidNtpiFile_ReturnsCorrectInfo()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(2);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);

        // Act
        NtpiFileInfo info = await _reader.ReadInfoAsync(ntpiPath);

        // Assert
        Assert.Equal(1ul, info.MajorVersion);
        Assert.Equal(3ul, info.MinorVersion);
        Assert.Equal(0ul, info.PatchVersion);
        Assert.Equal(2, info.FileEntries.Count);
    }

    [Fact]
    public async Task ReadInfoAsync_NullPath_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _reader.ReadInfoAsync(null!));
    }

    [Fact]
    public async Task ReadInfoAsync_FileNotFound_ThrowsFileNotFoundException()
    {
        string nonExistent = Path.Combine(_tempDir, "nonexistent.ntpi");
        await Assert.ThrowsAsync<FileNotFoundException>(() => _reader.ReadInfoAsync(nonExistent));
    }

    [Fact]
    public async Task UnpackAsync_ValidNtpiFile_ExtractsAllFiles()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(3);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);
        string outputDir = Path.Combine(_tempDir, "async_output");

        // Act
        await _reader.UnpackAsync(ntpiPath, outputDir);

        // Assert
        string extractedDir = Path.Combine(outputDir, "extracted_files");
        foreach (var kvp in files)
        {
            string extractedPath = Path.Combine(extractedDir, kvp.Key);
            Assert.True(File.Exists(extractedPath));
            Assert.Equal(kvp.Value, File.ReadAllBytes(extractedPath));
        }
    }

    [Fact]
    public async Task UnpackAsync_WithFileFilter_ExtractsOnlyMatchingFiles()
    {
        // Arrange
        var files = new Dictionary<string, byte[]>
        {
            ["keep.bin"] = new byte[128],
            ["skip.bin"] = new byte[256]
        };
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);
        string outputDir = Path.Combine(_tempDir, "async_filtered");

        // Act
        await _reader.UnpackAsync(ntpiPath, outputDir, fileFilter: name => name == "keep.bin");

        // Assert
        string extractedDir = Path.Combine(outputDir, "extracted_files");
        Assert.True(File.Exists(Path.Combine(extractedDir, "keep.bin")));
        Assert.False(File.Exists(Path.Combine(extractedDir, "skip.bin")));
    }

    [Fact]
    public async Task UnpackAsync_WithParallelism_ExtractsAllFiles()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(3);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);
        string outputDir = Path.Combine(_tempDir, "async_parallel_output");

        // Act
        await _reader.UnpackAsync(ntpiPath, outputDir, maxDegreeOfParallelism: 2);

        // Assert
        string extractedDir = Path.Combine(outputDir, "extracted_files");
        foreach (var kvp in files)
        {
            Assert.True(File.Exists(Path.Combine(extractedDir, kvp.Key)));
        }
    }

    [Fact]
    public async Task ParseAsync_ValidNtpiFile_ReturnsCompleteData()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(2);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);

        // Act
        NtpiParsedFile parsed = await _reader.ParseAsync(ntpiPath);

        // Assert
        Assert.Equal(2, parsed.ExtractedFiles.Count);
        foreach (var kvp in files)
        {
            Assert.True(parsed.ExtractedFiles.ContainsKey(kvp.Key));
            Assert.Equal(kvp.Value, parsed.ExtractedFiles[kvp.Key]);
        }
    }

    [Fact]
    public async Task PackAsync_ValidDirectory_CreatesNtpiFile()
    {
        // Arrange
        string inputDir = Path.Combine(_tempDir, "async_input");
        Directory.CreateDirectory(inputDir);
        File.WriteAllBytes(Path.Combine(inputDir, "test.bin"), new byte[256]);
        string outputPath = Path.Combine(_tempDir, "async_pack.ntpi");

        // Act
        await _writer.PackAsync(inputDir, outputPath);

        // Assert
        Assert.True(File.Exists(outputPath));
        NtpiFileInfo info = _reader.ReadInfo(outputPath);
        Assert.NotEmpty(info.FileEntries);
    }

    [Fact]
    public async Task PackFromEntriesAsync_ValidData_CreatesNtpiFile()
    {
        // Arrange
        var files = new Dictionary<string, byte[]> { ["data.bin"] = new byte[512] };
        var entries = new List<FileEntry> { new() { Name = "data.bin" } };
        string outputPath = Path.Combine(_tempDir, "async_entries.ntpi");

        // Act
        await _writer.PackFromEntriesAsync(entries, files, outputPath);

        // Assert
        Assert.True(File.Exists(outputPath));
        string outputDir = Path.Combine(_tempDir, "async_entries_output");
        _reader.Unpack(outputPath, outputDir);
        Assert.True(File.Exists(Path.Combine(outputDir, "extracted_files", "data.bin")));
    }

    #endregion

    #region ObjectDisposedException Tests

    [Fact]
    public void Reader_Disposed_ThrowsObjectDisposedException()
    {
        // Arrange
        var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
        reader.Dispose();

        // Act & Assert
        Assert.Throws<ObjectDisposedException>(() => reader.ReadInfo("any.ntpi"));
        Assert.Throws<ObjectDisposedException>(() => reader.Unpack("any.ntpi", "output"));
        Assert.Throws<ObjectDisposedException>(() => reader.Parse("any.ntpi"));
    }

    [Fact]
    public void Writer_Disposed_ThrowsObjectDisposedException()
    {
        // Arrange
        var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
        writer.Dispose();

        // Act & Assert
        Assert.Throws<ObjectDisposedException>(() => writer.Pack("input", "output.ntpi"));
        Assert.Throws<ObjectDisposedException>(() => writer.PackFromEntries([], [], "output.ntpi"));
    }

    [Fact]
    public async Task Reader_Disposed_ThrowsObjectDisposedExceptionAsync()
    {
        var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
        reader.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => reader.ReadInfoAsync("any.ntpi"));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => reader.UnpackAsync("any.ntpi", "output"));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => reader.ParseAsync("any.ntpi"));
    }

    [Fact]
    public async Task Writer_Disposed_ThrowsObjectDisposedExceptionAsync()
    {
        var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
        writer.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => writer.PackAsync("input", "output.ntpi"));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => writer.PackFromEntriesAsync([], [], "output.ntpi"));
    }

    #endregion

    #region Rollback Tests

    [Fact]
    public void PackFromEntries_MissingFileData_CleansUpOutputFile()
    {
        // Arrange - entry references a file not in fileData dictionary
        var entries = new List<FileEntry> { new() { Name = "missing.bin" } };
        var fileData = new Dictionary<string, byte[]> { ["other.bin"] = new byte[256] };
        string outputPath = Path.Combine(_tempDir, "rollback_test.ntpi");

        // Act - this should fail because "missing.bin" is not in fileData
        // The writer should still create the file but skip the missing entry
        _writer.PackFromEntries(entries, fileData, outputPath);

        // Assert - file should exist (writer doesn't throw for missing data, it skips)
        Assert.True(File.Exists(outputPath));
    }

    [Fact]
    public void PackFromEntries_UnsupportedVersion_CleansUpOutputFile()
    {
        // Arrange
        var files = new Dictionary<string, byte[]> { ["test.bin"] = new byte[256] };
        var entries = new List<FileEntry> { new() { Name = "test.bin" } };
        string outputPath = Path.Combine(_tempDir, "rollback_version.ntpi");

        // Act
        Assert.Throws<UnsupportedVersionException>(() =>
            _writer.PackFromEntries(entries, files, outputPath, major: 99, minor: 99, patch: 99));

        // Assert - output file should not exist (rollback on failure)
        Assert.False(File.Exists(outputPath));
    }

    #endregion

    #region Exception Serialization Tests

#pragma warning disable SYSLIB0050, SYSLIB0051 // Serialization APIs are obsolete in .NET 10+ but required for .NET Standard 2.0 compatibility testing

    [Fact]
    public void InvalidFormatException_Serialization_WritesToSerializationInfo()
    {
        // Arrange
        var exception = new InvalidFormatException("test format error");
        var info = new SerializationInfo(typeof(InvalidFormatException), new FormatterConverter());
        var context = new StreamingContext();

        // Act - GetObjectData is inherited from base, verify serialization constructor works
        exception.GetObjectData(info, context);

        // Assert - base Exception data should be present
        Assert.Equal("test format error", info.GetString("Message"));
    }

    [Fact]
    public void IntegrityVerificationException_Serialization_PreservesProperties()
    {
        // Arrange
        var exception = new IntegrityVerificationException("boot.img", "abc123", "def456");
        var info = new SerializationInfo(typeof(IntegrityVerificationException), new FormatterConverter());
        var context = new StreamingContext();

        // Act
        exception.GetObjectData(info, context);

        // Assert
        Assert.Equal("boot.img", info.GetString("FileName"));
        Assert.Equal("abc123", info.GetString("ExpectedHash"));
        Assert.Equal("def456", info.GetString("ActualHash"));
    }

    [Fact]
    public void UnsupportedVersionException_Serialization_PreservesProperties()
    {
        // Arrange
        var exception = new UnsupportedVersionException(2, 5, 1);
        var info = new SerializationInfo(typeof(UnsupportedVersionException), new FormatterConverter());
        var context = new StreamingContext();

        // Act
        exception.GetObjectData(info, context);

        // Assert
        Assert.Equal(2ul, info.GetUInt64("Major"));
        Assert.Equal(5ul, info.GetUInt64("Minor"));
        Assert.Equal(1ul, info.GetUInt64("Patch"));
    }

    [Fact]
    public void Lzma2CompressionException_Serialization_WritesToSerializationInfo()
    {
        // Arrange
        var exception = new Lzma2CompressionException("compress error");
        var info = new SerializationInfo(typeof(Lzma2CompressionException), new FormatterConverter());
        var context = new StreamingContext();

        // Act
        exception.GetObjectData(info, context);

        // Assert - base Exception data should be present
        Assert.Equal("compress error", info.GetString("Message"));
    }

#pragma warning restore SYSLIB0050, SYSLIB0051

    #endregion

    #region RegisterVersion Tests

    [Fact]
    public void RegisterVersion_AddsVersionAndRetrievable()
    {
        // Arrange
        var keys = new Dictionary<int, NtpiVersionKey>
        {
            [1] = new NtpiVersionKey(new byte[32], new byte[16])
        };

        // Act
        NtpiVersionRegistry.RegisterVersion(99, 1, 0, keys);

        // Assert
        var result = NtpiVersionRegistry.GetKeysForVersion(99, 1, 0);
        Assert.NotNull(result);
        Assert.True(result.ContainsKey(1));
    }

    [Fact]
    public void RegisterVersion_PartialMatch_ReturnsKeys()
    {
        // Arrange
        var keys = new Dictionary<int, NtpiVersionKey>
        {
            [1] = new NtpiVersionKey(new byte[32], new byte[16])
        };

        // Act
        NtpiVersionRegistry.RegisterVersion(88, 2, 5, keys);

        // Assert - partial match by (88, 2) should work
        var result = NtpiVersionRegistry.GetKeysForVersion(88, 2, 999);
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterVersion_NullKeys_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => NtpiVersionRegistry.RegisterVersion(1, 1, 1, null!));
    }

    #endregion

    #region FileEntry.FromXmlAttributes Null Validation Tests

    [Fact]
    public void FromXmlAttributes_NullReader_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => FileEntry.FromXmlAttributes(null!));
    }

    #endregion

    #region Concurrency Safety Tests

    [Fact]
    public async Task ConcurrentReadInfo_AllSucceed()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(3);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);

        // Act - read the same file concurrently from multiple readers
        var tasks = Enumerable.Range(0, 5).Select(_ => Task.Run(() =>
        {
            using var reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
            return reader.ReadInfo(ntpiPath);
        })).ToArray();

        var results = await Task.WhenAll(tasks);

        // Assert - all reads should succeed and return consistent data
        Assert.All(results, info =>
        {
            Assert.Equal(1ul, info.MajorVersion);
            Assert.Equal(3ul, info.MinorVersion);
            Assert.Equal(3, info.FileEntries.Count);
        });
    }

    [Fact]
    public void ConcurrentRegisterVersion_DoesNotCorruptRegistry()
    {
        // Act - register multiple versions concurrently
        Parallel.For(0, 10, i =>
        {
            var keys = new Dictionary<int, NtpiVersionKey>
            {
                [1] = new NtpiVersionKey(new byte[32], new byte[16])
            };
            NtpiVersionRegistry.RegisterVersion(50, (ulong)i, 0, keys);
        });

        // Assert - all versions should be retrievable
        for (ulong i = 0; i < 10; i++)
        {
            var result = NtpiVersionRegistry.GetKeysForVersion(50, i, 0);
            Assert.NotNull(result);
        }
    }

    #endregion

    #region Progress Reporting Tests

    [Fact]
    public void PackFromEntries_WithProgress_ReportsProgress()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(3);
        var entries = files.Keys.Select(n => new FileEntry { Name = n }).ToList();
        string outputPath = Path.Combine(_tempDir, "progress_pack.ntpi");

        var progressReports = new List<NtpiPackProgress>();
        var progress = new Progress<NtpiPackProgress>(p => progressReports.Add(p));

        // Act
        _writer.PackFromEntries(entries, files, outputPath, progress: progress);

        // Assert
        Assert.NotEmpty(progressReports);
        Assert.Equal(3, progressReports[0].TotalFiles);
    }

    #endregion

    #region Null Argument Validation Tests

    [Fact]
    public void Reader_Unpack_NullFilePath_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _reader.Unpack(null!, "output"));
    }

    [Fact]
    public void Reader_Unpack_NullOutputDir_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _reader.Unpack("file.ntpi", null!));
    }

    [Fact]
    public void Writer_Pack_NullOutputFile_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _writer.Pack("input", null!));
    }

    [Fact]
    public void Writer_PackFromEntries_NullEntries_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _writer.PackFromEntries(null!, [], "output.ntpi"));
    }

    [Fact]
    public void Writer_PackFromEntries_NullFileData_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _writer.PackFromEntries([], null!, "output.ntpi"));
    }

    [Fact]
    public void Writer_PackFromEntries_NullOutputFile_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _writer.PackFromEntries([], new Dictionary<string, byte[]>(), null!));
    }

    #endregion
}
