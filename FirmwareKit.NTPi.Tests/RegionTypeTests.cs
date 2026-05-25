using FirmwareKit.NTPi.Models;
using Xunit;

namespace FirmwareKit.NTPi.Tests;

public class RegionTypeTests
{
    [Theory]
    [InlineData(RegionType.Metadata, ".xml")]
    [InlineData(RegionType.Patch, ".xml")]
    [InlineData(RegionType.RawProgram, ".xml")]
    [InlineData(RegionType.KeyMap, ".bin")]
    [InlineData(RegionType.FileIndex, ".xml")]
    [InlineData(RegionType.Region6, ".bin")]
    public void GetFileExtension_ReturnsCorrectExtensions(RegionType type, string expectedExtension)
    {
        // Act
        string extension = type.GetFileExtension();

        // Assert
        Assert.Equal(expectedExtension, extension);
    }

    [Theory]
    [InlineData(RegionType.Metadata, "Metadata")]
    [InlineData(RegionType.Patch, "Patch")]
    [InlineData(RegionType.RawProgram, "RawProgram")]
    [InlineData(RegionType.KeyMap, "KeyMap")]
    [InlineData(RegionType.FileIndex, "FileIndex")]
    [InlineData(RegionType.Region6, "Region6")]
    public void GetRegionName_ReturnsCorrectNames(RegionType type, string expectedName)
    {
        // Act
        string name = type.GetRegionName();

        // Assert
        Assert.Equal(expectedName, name);
    }

    [Theory]
    [InlineData(RegionType.Metadata, "Metadata.xml")]
    [InlineData(RegionType.Patch, "Patch.xml")]
    [InlineData(RegionType.RawProgram, "RawProgram.xml")]
    [InlineData(RegionType.KeyMap, "KeyMap.bin")]
    [InlineData(RegionType.FileIndex, "FileIndex.xml")]
    [InlineData(RegionType.Region6, "region6block.bin")]
    public void GetDefaultFileName_ReturnsCorrectFileNames(RegionType type, string expectedFileName)
    {
        // Act
        string fileName = type.GetDefaultFileName();

        // Assert
        Assert.Equal(expectedFileName, fileName);
    }
}
