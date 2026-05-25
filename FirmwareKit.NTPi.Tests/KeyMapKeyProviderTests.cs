using FirmwareKit.NTPi.Crypto;
using Xunit;

namespace FirmwareKit.NTPi.Tests;

public class KeyMapKeyProviderTests
{
    [Fact]
    public void GetKey_ReturnsCorrectKeyFromKeyMap()
    {
        // Arrange - create a key map with known data
        byte[] keyMap = new byte[128];
        for (int i = 0; i < keyMap.Length; i++)
        {
            keyMap[i] = (byte)i;
        }

        var provider = new KeyMapKeyProvider(keyMap);

        // Act - get key at keyIndex=0, blockIdx=0
        byte[] key = provider.GetKey(0, 0);

        // Assert - offset should be (0 + 0) * 32 % 128 = 0
        Assert.Equal(32, key.Length);
        for (int i = 0; i < 32; i++)
        {
            Assert.Equal(keyMap[i], key[i]);
        }
    }

    [Fact]
    public void GetKey_WrapsAround_WhenExceedingKeyMapLength()
    {
        // Arrange - create a small key map (64 bytes = 2 key slots)
        byte[] keyMap = new byte[64];
        for (int i = 0; i < keyMap.Length; i++)
        {
            keyMap[i] = (byte)(i + 1);
        }

        var provider = new KeyMapKeyProvider(keyMap);

        // Act - get key at keyIndex=1, blockIdx=0
        // offset = (1 + 0) * 32 % 64 = 32
        byte[] key = provider.GetKey(1, 0);

        // Assert - should wrap around and read from offset 32
        Assert.Equal(32, key.Length);
        for (int i = 0; i < 32; i++)
        {
            Assert.Equal(keyMap[(32 + i) % 64], key[i]);
        }
    }

    [Fact]
    public void GetZeroIv_Returns16ZeroBytes()
    {
        // Act
        byte[] iv = KeyMapKeyProvider.GetZeroIv();

        // Assert
        Assert.Equal(16, iv.Length);
        Assert.All(iv, b => Assert.Equal(0, b));
    }
}
