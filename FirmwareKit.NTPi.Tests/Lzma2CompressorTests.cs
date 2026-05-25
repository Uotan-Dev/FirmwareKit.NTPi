using FirmwareKit.NTPi.Compression;
using System.Security.Cryptography;
using Xunit;

namespace FirmwareKit.NTPi.Tests;

public class Lzma2CompressorTests
{
    [Fact]
    public void Compress_Decompress_RoundTrip_PreservesData()
    {
        // Arrange
        var compressor = new Lzma2Compressor();
        byte[] originalData = new byte[256];
        RandomNumberGenerator.Fill(originalData);

        // Act
        byte[] compressed = compressor.Compress(originalData, (ulong)originalData.Length);
        byte[] decompressed = compressor.Decompress(compressed);

        // Assert
        Assert.Equal(originalData, decompressed);
    }

    [Fact]
    public void Compress_Decompress_RoundTrip_WithLargeData_PreservesData()
    {
        // Arrange
        var compressor = new Lzma2Compressor();
        byte[] originalData = new byte[2048];
        RandomNumberGenerator.Fill(originalData);

        // Act
        byte[] compressed = compressor.Compress(originalData, (ulong)originalData.Length);
        byte[] decompressed = compressor.Decompress(compressed);

        // Assert
        Assert.Equal(originalData, decompressed);
    }

    [Fact]
    public void Compress_NullData_ThrowsArgumentNullException()
    {
        // Arrange
        var compressor = new Lzma2Compressor();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => compressor.Compress(null!, 0));
    }

    [Fact]
    public void Compress_EmptyData_ThrowsArgumentException()
    {
        // Arrange
        var compressor = new Lzma2Compressor();

        // Act & Assert
        Assert.Throws<ArgumentException>(() => compressor.Compress(Array.Empty<byte>(), 0));
    }

    [Fact]
    public void Decompress_NullData_ThrowsArgumentNullException()
    {
        // Arrange
        var compressor = new Lzma2Compressor();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => compressor.Decompress(null!));
    }

    [Fact]
    public void Decompress_InvalidMagic_ThrowsArgumentException()
    {
        // Arrange
        var compressor = new Lzma2Compressor();
        byte[] invalidData = new byte[200];
        RandomNumberGenerator.Fill(invalidData);

        // Act & Assert
        Assert.Throws<ArgumentException>(() => compressor.Decompress(invalidData));
    }

    [Fact]
    public void Compress_ProducesHeaderWithValidMagic()
    {
        // Arrange
        var compressor = new Lzma2Compressor();
        byte[] originalData = new byte[100];
        RandomNumberGenerator.Fill(originalData);

        // Act
        byte[] compressed = compressor.Compress(originalData, (ulong)originalData.Length);

        // Assert - first 8 bytes should be "NTDECOMP"
        Assert.True(compressed.Length > 112);
        string magic = System.Text.Encoding.ASCII.GetString(compressed, 0, 8);
        Assert.Equal("NTDECOMP", magic);
    }
}
