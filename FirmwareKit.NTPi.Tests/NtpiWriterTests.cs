using FirmwareKit.NTPi.Compression;
using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Exceptions;
using FirmwareKit.NTPi.Models;
using FirmwareKit.NTPi.Tests.Helpers;
using Xunit;

namespace FirmwareKit.NTPi.Tests;

public class NtpiWriterTests : IDisposable
{
    private readonly string _tempDir;
    private readonly NtpiWriter _writer;
    private readonly NtpiReader _reader;

    public NtpiWriterTests()
    {
        _tempDir = NtpiTestHelper.CreateTempDirectory();
        _writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
        _reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
    }

    public void Dispose()
    {
        _writer.Dispose();
        _reader.Dispose();
        NtpiTestHelper.CleanupDirectory(_tempDir);
    }

    [Fact]
    public void Pack_ValidDirectory_CreatesNtpiFile()
    {
        // Arrange
        string inputDir = Path.Combine(_tempDir, "input");
        Directory.CreateDirectory(inputDir);
        File.WriteAllBytes(Path.Combine(inputDir, "test.bin"), new byte[256]);

        string outputPath = Path.Combine(_tempDir, "output.ntpi");

        // Act
        _writer.Pack(inputDir, outputPath);

        // Assert
        Assert.True(File.Exists(outputPath));
        Assert.True(new FileInfo(outputPath).Length > NtpiHeader.Size);

        // Verify the file can be read back
        NtpiFileInfo info = _reader.ReadInfo(outputPath);
        Assert.Equal(1ul, info.MajorVersion);
        Assert.Equal(3ul, info.MinorVersion);
        Assert.Equal(0ul, info.PatchVersion);
        Assert.NotEmpty(info.Regions);
    }

    [Fact]
    public void Pack_EmptyDirectory_CreatesNtpiFile()
    {
        // Arrange
        string inputDir = Path.Combine(_tempDir, "empty_input");
        Directory.CreateDirectory(inputDir);

        string outputPath = Path.Combine(_tempDir, "empty_output.ntpi");

        // Act
        _writer.Pack(inputDir, outputPath);

        // Assert
        Assert.True(File.Exists(outputPath));
        Assert.True(new FileInfo(outputPath).Length > NtpiHeader.Size);
    }

    [Fact]
    public void Pack_UnsupportedVersion_ThrowsUnsupportedVersionException()
    {
        // Arrange
        string inputDir = Path.Combine(_tempDir, "input_unsupported");
        Directory.CreateDirectory(inputDir);
        File.WriteAllBytes(Path.Combine(inputDir, "test.bin"), new byte[100]);

        string outputPath = Path.Combine(_tempDir, "unsupported.ntpi");

        // Act & Assert
        Assert.Throws<UnsupportedVersionException>(() =>
            _writer.Pack(inputDir, outputPath, major: 99, minor: 99, patch: 99));
    }

    [Fact]
    public void Pack_NullInputDir_ThrowsArgumentNullException()
    {
        // Arrange
        string outputPath = Path.Combine(_tempDir, "null_dir.ntpi");

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => _writer.Pack(null!, outputPath));
    }

    [Fact]
    public void Pack_NonExistentDirectory_ThrowsDirectoryNotFoundException()
    {
        // Arrange
        string nonExistentDir = Path.Combine(_tempDir, "does_not_exist");
        string outputPath = Path.Combine(_tempDir, "nonexistent.ntpi");

        // Act & Assert
        Assert.Throws<DirectoryNotFoundException>(() => _writer.Pack(nonExistentDir, outputPath));
    }

    [Fact]
    public void PackFromEntries_ValidData_CreatesNtpiFile()
    {
        // Arrange
        var files = new Dictionary<string, byte[]>
        {
            ["boot.img"] = new byte[512],
            ["system.img"] = new byte[1024]
        };

        var entries = files.Keys.Select(name => new FileEntry { Name = name }).ToList();
        string outputPath = Path.Combine(_tempDir, "entries_output.ntpi");

        // Act
        _writer.PackFromEntries(entries, files, outputPath);

        // Assert
        Assert.True(File.Exists(outputPath));

        NtpiFileInfo info = _reader.ReadInfo(outputPath);
        Assert.Equal(2, info.FileEntries.Count);
        Assert.Contains(info.FileEntries, e => e.Name == "boot.img");
        Assert.Contains(info.FileEntries, e => e.Name == "system.img");
    }

    [Fact]
    public void RoundTrip_PackThenUnpack_PreservesFileContent()
    {
        // Arrange
        var originalFiles = NtpiTestHelper.CreateSampleFiles(3, minSize: 200, maxSize: 800);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(originalFiles, _tempDir);
        string outputDir = Path.Combine(_tempDir, "roundtrip_output");

        // Act
        _reader.Unpack(ntpiPath, outputDir);

        // Assert
        string extractedDir = Path.Combine(outputDir, "extracted_files");
        foreach (var kvp in originalFiles)
        {
            string extractedPath = Path.Combine(extractedDir, kvp.Key);
            Assert.True(File.Exists(extractedPath));
            byte[] extractedData = File.ReadAllBytes(extractedPath);
            Assert.Equal(kvp.Value, extractedData);
        }
    }
}
