using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Exceptions;
using FirmwareKit.NTPi.Helpers;
using FirmwareKit.NTPi.Models;
using System.Buffers;

namespace FirmwareKit.NTPi.Reader;

/// <summary>
/// <para>负责遍历 NTPI 固件包中的加密区域链，解密并提取各区域的载荷数据。</para>
/// Responsible for walking the encrypted region chain in NTPI firmware packages, decrypting and extracting region payloads.
/// </summary>
internal class NtpiRegionWalker
{
    private readonly ICryptoProvider _cryptoProvider;

    /// <summary>
    /// <para>使用指定的加密提供者初始化 <see cref="NtpiRegionWalker"/> 的新实例。</para>
    /// Initializes a new instance of <see cref="NtpiRegionWalker"/> with the specified crypto provider.
    /// </summary>
    /// <param name="cryptoProvider">
    /// <para>AES 加密解密服务提供者。</para>
    /// The AES encryption and decryption service provider.
    /// </param>
    public NtpiRegionWalker(ICryptoProvider cryptoProvider)
    {
        _cryptoProvider = cryptoProvider ?? throw new ArgumentNullException(nameof(cryptoProvider));
    }

    /// <summary>
    /// <para>从内存中的文件数据遍历区域链，对每个区域调用回调函数。</para>
    /// Walks the region chain from in-memory file data, invoking a callback for each region.
    /// </summary>
    /// <param name="fileData">
    /// <para>完整的文件数据。</para>
    /// The complete file data.
    /// </param>
    /// <param name="fileLength">
    /// <para>文件数据的有效长度。</para>
    /// The valid length of the file data.
    /// </param>
    /// <param name="header">
    /// <para>已解析的 NTPI 文件头。</para>
    /// The parsed NTPI file header.
    /// </param>
    /// <param name="keyProvider">
    /// <para>密钥提供者。</para>
    /// The key provider.
    /// </param>
    /// <param name="onRegion">
    /// <para>每个区域的回调函数，参数为区域类型、区域大小、载荷数据和在文件中的偏移。</para>
    /// Callback for each region, with parameters for region type, size, payload data, and offset in the file.
    /// </param>
    public void WalkRegionChain(byte[] fileData, int fileLength, NtpiHeader header, IKeyProvider keyProvider,
        Action<RegionType, long, byte[], int> onRegion)
    {
        long currentOffset = NtpiHeader.Size;
        RegionHeader currentRegion = header.FirstRegionHeader;

        while (currentRegion.RegionSize > 0)
        {
            if (currentOffset + (long)currentRegion.RegionSize > fileLength)
                throw new InvalidFormatException(
                    $"Region data exceeds file boundaries: offset {currentOffset} + size {currentRegion.RegionSize} > file length {fileLength}.");

            var regionType = (RegionType)currentRegion.RegionType;
            long regionSize = (long)currentRegion.RegionSize;

            if (regionType == RegionType.Region6)
            {
                onRegion(regionType, regionSize, fileData, (int)currentOffset);
                break;
            }

            var keyInfo = keyProvider.GetKey(regionType)
                ?? throw new InvalidFormatException(
                    $"No decryption key found for region type {regionType} ({regionType.GetRegionName()}).");

            int regionSizeInt = (int)regionSize;
            byte[] regionDataRent = ArrayPool<byte>.Shared.Rent(regionSizeInt);
            try
            {
                Buffer.BlockCopy(fileData, (int)currentOffset, regionDataRent, 0, regionSizeInt);

                byte[] dataToDecrypt = regionSizeInt == regionDataRent.Length
                    ? regionDataRent
                    : regionDataRent.AsSpan(0, regionSizeInt).ToArray();
                byte[] decrypted = _cryptoProvider.Decrypt(dataToDecrypt, keyInfo.Key, keyInfo.Iv);

                var blockHeader = StructHelper.ReadRegionBlockHeader(decrypted);

                long realSize = (long)blockHeader.RealSize;
                int blockHeaderSize = 40;

                if (decrypted.Length < blockHeaderSize + realSize)
                    throw new InvalidFormatException(
                        $"Decrypted region data is too small for region {regionType}: " +
                        $"expected {blockHeaderSize + realSize} bytes, got {decrypted.Length} bytes.");

                byte[] payload = decrypted.AsSpan(blockHeaderSize, (int)realSize).ToArray();

                onRegion(regionType, regionSize, payload, 0);

                if (blockHeader.NextHeader.RegionSize == 0)
                    break;

                currentOffset += regionSize;
                currentRegion = blockHeader.NextHeader;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(regionDataRent);
            }
        }
    }

    /// <summary>
    /// <para>从流中遍历区域链，对每个区域调用回调函数（流式读取，避免全量加载）。</para>
    /// Walks the region chain from a stream, invoking callbacks for each region (streaming, avoids full load).
    /// </summary>
    /// <param name="stream">
    /// <para>要读取的流。</para>
    /// The stream to read from.
    /// </param>
    /// <param name="header">
    /// <para>已解析的 NTPI 文件头。</para>
    /// The parsed NTPI file header.
    /// </param>
    /// <param name="keyProvider">
    /// <para>密钥提供者。</para>
    /// The key provider.
    /// </param>
    /// <param name="onRegion">
    /// <para>每个区域的回调函数。</para>
    /// Callback for each region.
    /// </param>
    /// <param name="onRegion6Offset">
    /// <para>Region6 偏移的回调函数。</para>
    /// Callback for Region6 offset.
    /// </param>
    public void WalkRegionChainStreaming(Stream stream, NtpiHeader header, IKeyProvider keyProvider,
        Action<RegionType, long, byte[]> onRegion, Action<long, long> onRegion6Offset)
    {
        long currentOffset = NtpiHeader.Size;
        RegionHeader currentRegion = header.FirstRegionHeader;

        while (currentRegion.RegionSize > 0)
        {
            var regionType = (RegionType)currentRegion.RegionType;
            long regionSize = (long)currentRegion.RegionSize;

            if (regionType == RegionType.Region6)
            {
                onRegion6Offset(currentOffset, regionSize);
                break;
            }

            var keyInfo = keyProvider.GetKey(regionType)
                ?? throw new InvalidFormatException(
                    $"No decryption key found for region type {regionType} ({regionType.GetRegionName()}).");

            int regionSizeInt = (int)regionSize;
            byte[] regionDataRent = ArrayPool<byte>.Shared.Rent(regionSizeInt);
            try
            {
                NtpiStreamHelper.ReadExact(stream, regionDataRent, 0, regionSizeInt);

                byte[] dataToDecrypt = regionSizeInt == regionDataRent.Length
                    ? regionDataRent
                    : regionDataRent.AsSpan(0, regionSizeInt).ToArray();
                byte[] decrypted = _cryptoProvider.Decrypt(dataToDecrypt, keyInfo.Key, keyInfo.Iv);

                var blockHeader = StructHelper.ReadRegionBlockHeader(decrypted);

                long realSize = (long)blockHeader.RealSize;
                const int blockHeaderSize = 40;

                if (decrypted.Length < blockHeaderSize + realSize)
                    throw new InvalidFormatException(
                        $"Decrypted region data is too small for region {regionType}: " +
                        $"expected {blockHeaderSize + realSize} bytes, got {decrypted.Length} bytes.");

                byte[] payload = decrypted.AsSpan(blockHeaderSize, (int)realSize).ToArray();

                onRegion(regionType, regionSize, payload);

                if (blockHeader.NextHeader.RegionSize == 0)
                    break;

                currentOffset += regionSize;
                currentRegion = blockHeader.NextHeader;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(regionDataRent);
            }
        }
    }

    /// <summary>
    /// <para>异步从流中遍历区域链，对每个区域调用回调函数。</para>
    /// Asynchronously walks the region chain from a stream, invoking callbacks for each region.
    /// </summary>
    /// <param name="stream">
    /// <para>要读取的流。</para>
    /// The stream to read from.
    /// </param>
    /// <param name="header">
    /// <para>已解析的 NTPI 文件头。</para>
    /// The parsed NTPI file header.
    /// </param>
    /// <param name="keyProvider">
    /// <para>密钥提供者。</para>
    /// The key provider.
    /// </param>
    /// <param name="onRegion">
    /// <para>每个区域的回调函数。</para>
    /// Callback for each region.
    /// </param>
    /// <param name="onRegion6Offset">
    /// <para>Region6 偏移的回调函数。</para>
    /// Callback for Region6 offset.
    /// </param>
    /// <param name="cancellationToken">
    /// <para>取消令牌。</para>
    /// The cancellation token.
    /// </param>
    public async Task WalkRegionChainStreamingAsync(Stream stream, NtpiHeader header, IKeyProvider keyProvider,
        Action<RegionType, long, byte[]> onRegion, Action<long, long> onRegion6Offset, CancellationToken cancellationToken)
    {
        long currentOffset = NtpiHeader.Size;
        RegionHeader currentRegion = header.FirstRegionHeader;

        while (currentRegion.RegionSize > 0)
        {
            var regionType = (RegionType)currentRegion.RegionType;
            long regionSize = (long)currentRegion.RegionSize;

            if (regionType == RegionType.Region6)
            {
                onRegion6Offset(currentOffset, regionSize);
                break;
            }

            var keyInfo = keyProvider.GetKey(regionType)
                ?? throw new InvalidFormatException(
                    $"No decryption key found for region type {regionType} ({regionType.GetRegionName()}).");

            int regionSizeInt = (int)regionSize;
            byte[] regionDataRent = ArrayPool<byte>.Shared.Rent(regionSizeInt);
            try
            {
                await NtpiStreamHelper.ReadExactAsync(stream, regionDataRent, 0, regionSizeInt, cancellationToken).ConfigureAwait(false);

                byte[] dataToDecrypt = regionSizeInt == regionDataRent.Length
                    ? regionDataRent
                    : regionDataRent.AsSpan(0, regionSizeInt).ToArray();
                byte[] decrypted = _cryptoProvider.Decrypt(dataToDecrypt, keyInfo.Key, keyInfo.Iv);

                var blockHeader = StructHelper.ReadRegionBlockHeader(decrypted);

                long realSize = (long)blockHeader.RealSize;
                const int blockHeaderSize = 40;

                if (decrypted.Length < blockHeaderSize + realSize)
                    throw new InvalidFormatException(
                        $"Decrypted region data is too small for region {regionType}: " +
                        $"expected {blockHeaderSize + realSize} bytes, got {decrypted.Length} bytes.");

                byte[] payload = decrypted.AsSpan(blockHeaderSize, (int)realSize).ToArray();

                onRegion(regionType, regionSize, payload);

                if (blockHeader.NextHeader.RegionSize == 0)
                    break;

                currentOffset += regionSize;
                currentRegion = blockHeader.NextHeader;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(regionDataRent);
            }
        }
    }

    /// <summary>
    /// <para>从内存中的文件数据验证并读取 NTPI 文件头。</para>
    /// Validates and reads the NTPI file header from in-memory file data.
    /// </summary>
    /// <param name="fileData">
    /// <para>完整的文件数据。</para>
    /// The complete file data.
    /// </param>
    /// <returns>
    /// <para>验证后的 <see cref="NtpiHeader"/> 结构体。</para>
    /// The validated <see cref="NtpiHeader"/> struct.
    /// </returns>
    /// <exception cref="InvalidFormatException">
    /// <para>文件过小或魔数不正确。</para>
    /// The file is too small or the magic number is incorrect.
    /// </exception>
    public static NtpiHeader ValidateAndReadHeader(byte[] fileData)
    {
        if (fileData.Length < NtpiHeader.Size)
            throw new InvalidFormatException(
                $"File too small to contain NTPI header: {fileData.Length} bytes, expected at least {NtpiHeader.Size} bytes.");

        var header = StructHelper.ReadNtpiHeader(fileData);

        if (!header.IsValid())
            throw new InvalidFormatException(
                $"Invalid NTPI magic: expected 'NTPI', got '{header.GetMagicString()}'.");

        return header;
    }

    /// <summary>
    /// <para>从流中读取 NTPI 文件头。</para>
    /// Reads the NTPI file header from a stream.
    /// </summary>
    /// <param name="stream">
    /// <para>要读取的流。</para>
    /// The stream to read from.
    /// </param>
    /// <returns>
    /// <para>读取到的 <see cref="NtpiHeader"/> 结构体。</para>
    /// The read <see cref="NtpiHeader"/> struct.
    /// </returns>
    public static NtpiHeader ReadHeaderFromStream(Stream stream)
    {
        byte[] headerBuffer = ArrayPool<byte>.Shared.Rent(NtpiHeader.Size);
        try
        {
            NtpiStreamHelper.ReadExact(stream, headerBuffer, 0, NtpiHeader.Size);
            return StructHelper.ReadNtpiHeader(headerBuffer);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(headerBuffer);
        }
    }

    /// <summary>
    /// <para>异步从流中读取 NTPI 文件头。</para>
    /// Asynchronously reads the NTPI file header from a stream.
    /// </summary>
    /// <param name="stream">
    /// <para>要读取的流。</para>
    /// The stream to read from.
    /// </param>
    /// <param name="cancellationToken">
    /// <para>取消令牌。</para>
    /// The cancellation token.
    /// </param>
    /// <returns>
    /// <para>读取到的 <see cref="NtpiHeader"/> 结构体。</para>
    /// The read <see cref="NtpiHeader"/> struct.
    /// </returns>
    public static async Task<NtpiHeader> ReadHeaderFromStreamAsync(Stream stream, CancellationToken cancellationToken)
    {
        byte[] headerBuffer = ArrayPool<byte>.Shared.Rent(NtpiHeader.Size);
        try
        {
            await NtpiStreamHelper.ReadExactAsync(stream, headerBuffer, 0, NtpiHeader.Size, cancellationToken).ConfigureAwait(false);
            return StructHelper.ReadNtpiHeader(headerBuffer);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(headerBuffer);
        }
    }

    /// <summary>
    /// <para>从 FileIndex XML 数据中解析文件条目列表。</para>
    /// Parses file entry list from FileIndex XML data.
    /// </summary>
    /// <param name="fileIndexData">
    /// <para>FileIndex XML 的字节数据。</para>
    /// The byte data of the FileIndex XML.
    /// </param>
    /// <returns>
    /// <para>解析得到的文件条目列表。</para>
    /// The parsed list of file entries.
    /// </returns>
    /// <exception cref="InvalidFormatException">
    /// <para>XML 解析失败。</para>
    /// XML parsing failed.
    /// </exception>
    public static List<FileEntry> ParseFileEntries(byte[] fileIndexData)
    {
        try
        {
            var entries = new List<FileEntry>();
            using var stream = new MemoryStream(fileIndexData, false);
            var settings = new System.Xml.XmlReaderSettings
            {
                IgnoreWhitespace = true,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true,
                DtdProcessing = System.Xml.DtdProcessing.Prohibit
            };

            using var reader = System.Xml.XmlReader.Create(stream, settings);
            while (reader.Read())
            {
                if (reader.NodeType == System.Xml.XmlNodeType.Element && reader.Name == "file")
                {
                    entries.Add(FileEntry.FromXmlAttributes(reader));
                }
            }

            return entries;
        }
        catch (System.Xml.XmlException ex)
        {
            throw new InvalidFormatException("Failed to parse FileIndex XML.", ex);
        }
    }
}
