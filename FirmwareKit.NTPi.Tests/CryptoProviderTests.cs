using FirmwareKit.NTPi.Crypto;
using System.Security.Cryptography;
using Xunit;

namespace FirmwareKit.NTPi.Tests;

public class CryptoProviderTests
{
    private readonly AesCbcCryptoProvider _cryptoProvider;

    public CryptoProviderTests()
    {
        _cryptoProvider = new AesCbcCryptoProvider();
    }

    private static byte[] GenerateKey()
    {
        byte[] key = new byte[32];
        RandomNumberGenerator.Fill(key);
        return key;
    }

    private static byte[] GenerateIv()
    {
        byte[] iv = new byte[16];
        RandomNumberGenerator.Fill(iv);
        return iv;
    }

    [Fact]
    public void Decrypt_EncryptRoundTrip_ReturnsOriginalData()
    {
        // Arrange
        byte[] key = GenerateKey();
        byte[] iv = GenerateIv();
        byte[] originalData = new byte[256];
        RandomNumberGenerator.Fill(originalData);

        // Act
        byte[] encrypted = _cryptoProvider.Encrypt(originalData, key, iv);
        byte[] decrypted = _cryptoProvider.Decrypt(encrypted, key, iv);

        // Assert - decrypted data should match the original (block-aligned portion)
        byte[] expectedOriginal = originalData.Length % 16 == 0
            ? originalData
            : originalData.Take(originalData.Length - (originalData.Length % 16) + 16).ToArray();

        // The crypto provider pads to block size, so compare only the original length
        Assert.Equal(originalData.Length, decrypted.Length);
        Assert.Equal(originalData, decrypted);
    }

    [Fact]
    public void Encrypt_BlockAlignedData_NoPaddingNeeded()
    {
        // Arrange
        byte[] key = GenerateKey();
        byte[] iv = GenerateIv();
        byte[] data = new byte[160]; // 10 * 16 = 160 bytes, block-aligned
        RandomNumberGenerator.Fill(data);

        // Act
        byte[] encrypted = _cryptoProvider.Encrypt(data, key, iv);

        // Assert - encrypted size should equal original size for block-aligned data
        Assert.Equal(data.Length, encrypted.Length);
    }

    [Fact]
    public void Encrypt_NonBlockAlignedData_PadsToBlockSize()
    {
        // Arrange
        byte[] key = GenerateKey();
        byte[] iv = GenerateIv();
        byte[] data = new byte[100]; // Not a multiple of 16
        RandomNumberGenerator.Fill(data);

        // Act
        byte[] encrypted = _cryptoProvider.Encrypt(data, key, iv);

        // Assert - encrypted size should be padded to the next block boundary
        Assert.Equal(112, encrypted.Length); // Next multiple of 16 after 100 is 112
        Assert.Equal(0, encrypted.Length % 16);
    }

    [Fact]
    public void Decrypt_WithWrongKey_ReturnsGarbage()
    {
        // Arrange
        byte[] key1 = GenerateKey();
        byte[] key2 = GenerateKey();
        byte[] iv = GenerateIv();
        byte[] originalData = new byte[256];
        RandomNumberGenerator.Fill(originalData);

        // Act
        byte[] encrypted = _cryptoProvider.Encrypt(originalData, key1, iv);
        byte[] decrypted = _cryptoProvider.Decrypt(encrypted, key2, iv);

        // Assert - decrypted data should NOT match the original
        Assert.NotEqual(originalData, decrypted);
    }
}
