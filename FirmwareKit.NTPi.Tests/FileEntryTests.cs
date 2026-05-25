using FirmwareKit.NTPi.Models;
using System.Xml.Linq;
using Xunit;

namespace FirmwareKit.NTPi.Tests;

public class FileEntryTests
{
    [Fact]
    public void FromXmlElement_ParsesCorrectly()
    {
        // Arrange
        var element = new XElement("file",
            new XAttribute("Name", "boot.img"),
            new XAttribute("OriginalLength", "4096"),
            new XAttribute("Length", "2048"),
            new XAttribute("FileSha256Hash", "abc123def456"),
            new XAttribute("KeyIndex", "3"),
            new XAttribute("Offset", "1024"));

        // Act
        FileEntry entry = FileEntry.FromXmlElement(element);

        // Assert
        Assert.Equal("boot.img", entry.Name);
        Assert.Equal(4096, entry.OriginalLength);
        Assert.Equal(2048, entry.Length);
        Assert.Equal("abc123def456", entry.FileSha256Hash);
        Assert.Equal(3, entry.KeyIndex);
        Assert.Equal(1024, entry.Offset);
    }

    [Fact]
    public void ToXmlElement_GeneratesCorrectXml()
    {
        // Arrange
        var entry = new FileEntry
        {
            Name = "system.img",
            OriginalLength = 8192,
            Length = 4096,
            FileSha256Hash = "deadbeef",
            KeyIndex = 7,
            Offset = 2048
        };

        // Act
        XElement element = entry.ToXmlElement();

        // Assert
        Assert.Equal("file", element.Name);
        Assert.Equal("system.img", element.Attribute("Name")?.Value);
        Assert.Equal("8192", element.Attribute("OriginalLength")?.Value);
        Assert.Equal("4096", element.Attribute("Length")?.Value);
        Assert.Equal("deadbeef", element.Attribute("FileSha256Hash")?.Value);
        Assert.Equal("7", element.Attribute("KeyIndex")?.Value);
        Assert.Equal("2048", element.Attribute("Offset")?.Value);
    }

    [Fact]
    public void RoundTrip_FromAndToXml_PreservesData()
    {
        // Arrange
        var original = new FileEntry
        {
            Name = "vendor.img",
            OriginalLength = 16384,
            Length = 8192,
            FileSha256Hash = "a1b2c3d4e5f6",
            KeyIndex = 12,
            Offset = 4096
        };

        // Act
        XElement xml = original.ToXmlElement();
        FileEntry restored = FileEntry.FromXmlElement(xml);

        // Assert
        Assert.Equal(original.Name, restored.Name);
        Assert.Equal(original.OriginalLength, restored.OriginalLength);
        Assert.Equal(original.Length, restored.Length);
        Assert.Equal(original.FileSha256Hash, restored.FileSha256Hash);
        Assert.Equal(original.KeyIndex, restored.KeyIndex);
        Assert.Equal(original.Offset, restored.Offset);
    }
}
