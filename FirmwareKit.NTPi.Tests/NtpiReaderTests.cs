using FirmwareKit.NTPi.Compression;
using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Exceptions;
using FirmwareKit.NTPi.Models;
using FirmwareKit.NTPi.Tests.Helpers;
using Xunit;

namespace FirmwareKit.NTPi.Tests;

public class NtpiReaderTests : IDisposable
{
    private readonly string _tempDir;
    private readonly NtpiReader _reader;

    public NtpiReaderTests()
    {
        _tempDir = NtpiTestHelper.CreateTempDirectory();
        _reader = new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
    }

    public void Dispose()
    {
        _reader.Dispose();
        NtpiTestHelper.CleanupDirectory(_tempDir);
    }

    [Fact]
    public void ReadInfo_ValidNtpiFile_ReturnsCorrectInfo()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(3);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);

        // Act
        NtpiFileInfo info = _reader.ReadInfo(ntpiPath);

        // Assert
        Assert.Equal(1ul, info.MajorVersion);
        Assert.Equal(3ul, info.MinorVersion);
        Assert.Equal(0ul, info.PatchVersion);
        Assert.NotEmpty(info.Regions);
        Assert.Equal(3, info.FileEntries.Count);

        foreach (var expectedName in files.Keys)
        {
            Assert.Contains(info.FileEntries, e => e.Name == expectedName);
        }
    }

    [Fact]
    public void ReadInfo_InvalidMagic_ThrowsInvalidFormatException()
    {
        // Arrange - create a file with wrong magic bytes
        string invalidPath = Path.Combine(_tempDir, "invalid.ntpi");
        byte[] data = new byte[256];
        // Write "XXXX" instead of "NTPI" at the beginning
        data[0] = (byte)'X';
        data[1] = (byte)'X';
        data[2] = (byte)'X';
        data[3] = (byte)'X';
        File.WriteAllBytes(invalidPath, data);

        // Act & Assert
        Assert.Throws<InvalidFormatException>(() => _reader.ReadInfo(invalidPath));
    }

    [Fact]
    public void ReadInfo_FileTooSmall_ThrowsInvalidFormatException()
    {
        // Arrange - create a file smaller than the NTPI header size (48 bytes)
        string smallPath = Path.Combine(_tempDir, "small.ntpi");
        byte[] data = new byte[10];
        File.WriteAllBytes(smallPath, data);

        // Act & Assert
        Assert.Throws<InvalidFormatException>(() => _reader.ReadInfo(smallPath));
    }

    [Fact]
    public void ReadInfo_UnsupportedVersion_ThrowsUnsupportedVersionException()
    {
        // Arrange - create an NTPI file with version 99.99.99
        var files = NtpiTestHelper.CreateSampleFiles(1);
        string ntpiPath = Path.Combine(_tempDir, "unsupported.ntpi");

        using (var writer = new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor()))
        {
            Assert.Throws<UnsupportedVersionException>(() =>
                writer.PackFromEntries(
                    files.Keys.Select(n => new FileEntry { Name = n }).ToList(),
                    files,
                    ntpiPath,
                    major: 99,
                    minor: 99,
                    patch: 99));
        }
    }

    [Fact]
    public void Unpack_ValidNtpiFile_ExtractsAllFiles()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(3);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);
        string outputDir = Path.Combine(_tempDir, "output");

        // Act
        _reader.Unpack(ntpiPath, outputDir);

        // Assert
        string extractedDir = Path.Combine(outputDir, "extracted_files");
        Assert.True(Directory.Exists(extractedDir));

        foreach (var kvp in files)
        {
            string extractedPath = Path.Combine(extractedDir, kvp.Key);
            Assert.True(File.Exists(extractedPath));
            byte[] extractedData = File.ReadAllBytes(extractedPath);
            Assert.Equal(kvp.Value, extractedData);
        }
    }

    [Fact]
    public void Unpack_WithProgress_ReportsProgress()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(2);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);
        string outputDir = Path.Combine(_tempDir, "output_progress");

        var progressReports = new List<NtpiExtractionProgress>();
        var progress = new Progress<NtpiExtractionProgress>(p => progressReports.Add(p));

        // Act
        _reader.Unpack(ntpiPath, outputDir, progress);

        // Assert
        Assert.NotEmpty(progressReports);
        Assert.True(progressReports.Count >= 2, "Progress should be reported for each file.");
        Assert.Equal(2, progressReports[0].TotalFiles);
    }

    [Fact]
    public void Parse_ValidNtpiFile_ReturnsCompleteData()
    {
        // Arrange
        var files = NtpiTestHelper.CreateSampleFiles(2);
        string ntpiPath = NtpiTestHelper.CreateTestNtpiFileOnDisk(files, _tempDir);

        // Act
        NtpiParsedFile parsed = _reader.Parse(ntpiPath);

        // Assert
        Assert.True(parsed.Header.IsValid());
        Assert.Equal(1ul, parsed.Header.VersionMajor);
        Assert.Equal(3ul, parsed.Header.VersionMinor);
        Assert.Equal(0ul, parsed.Header.VersionPatch);
        Assert.NotEmpty(parsed.Regions);
        Assert.Equal(2, parsed.FileEntries.Count);
        Assert.Equal(2, parsed.ExtractedFiles.Count);

        foreach (var kvp in files)
        {
            Assert.True(parsed.ExtractedFiles.ContainsKey(kvp.Key));
            Assert.Equal(kvp.Value, parsed.ExtractedFiles[kvp.Key]);
        }
    }

    [Fact]
    public void Unpack_FileNotFound_ThrowsFileNotFoundException()
    {
        // Arrange
        string nonExistentPath = Path.Combine(_tempDir, "nonexistent.ntpi");
        string outputDir = Path.Combine(_tempDir, "output_notfound");

        // Act & Assert
        Assert.Throws<FileNotFoundException>(() => _reader.Unpack(nonExistentPath, outputDir));
    }

    [Fact]
    public void ReadInfo_NullPath_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => _reader.ReadInfo(null!));
    }
}
