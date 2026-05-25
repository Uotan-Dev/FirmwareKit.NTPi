using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Exceptions;
using FirmwareKit.NTPi.Models;
using Xunit;

namespace FirmwareKit.NTPi.Tests;

public class VersionKeyProviderTests
{
    [Fact]
    public void GetKeysForVersion_ExactMatch_ReturnsKeys()
    {
        // Act
        var keys = NtpiVersionRegistry.GetKeysForVersion(1, 3, 0);

        // Assert
        Assert.NotNull(keys);
        Assert.Equal(5, keys.Count);
        Assert.True(keys.ContainsKey(1));
        Assert.True(keys.ContainsKey(2));
        Assert.True(keys.ContainsKey(3));
        Assert.True(keys.ContainsKey(4));
        Assert.True(keys.ContainsKey(5));
    }

    [Fact]
    public void GetKeysForVersion_PartialMatch_ReturnsKeys()
    {
        // Act - version 1.3.5 should partially match 1.3.0
        var keys = NtpiVersionRegistry.GetKeysForVersion(1, 3, 5);

        // Assert
        Assert.NotNull(keys);
        Assert.Equal(5, keys.Count);
    }

    [Fact]
    public void GetKeysForVersion_NoMatch_ReturnsNull()
    {
        // Act
        var keys = NtpiVersionRegistry.GetKeysForVersion(99, 99, 99);

        // Assert
        Assert.Null(keys);
    }

    [Fact]
    public void VersionKeyProvider_ValidVersion_ReturnsKeyForEachRegion()
    {
        // Arrange
        var provider = new VersionKeyProvider(1, 3, 0);

        // Act & Assert - verify GetKey works for all 5 region types (1-5)
        for (int i = 1; i <= 5; i++)
        {
            var keyInfo = provider.GetKey((RegionType)i);
            Assert.NotNull(keyInfo);
            Assert.Equal(32, keyInfo.Value.Key.Length);
            Assert.Equal(16, keyInfo.Value.Iv.Length);
        }
    }

    [Fact]
    public void VersionKeyProvider_InvalidVersion_ThrowsUnsupportedVersionException()
    {
        // Act & Assert
        Assert.Throws<UnsupportedVersionException>(() => new VersionKeyProvider(99, 99, 99));
    }
}
