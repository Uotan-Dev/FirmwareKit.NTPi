using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Helpers;
using FirmwareKit.NTPi.Models;
using System.Buffers;
using System.Text;

namespace FirmwareKit.NTPi.Writer;

/// <summary>
/// <para>负责构建 NTPI 固件包中的加密区域（Region 1-5）和 Region6 数据。</para>
/// Responsible for building encrypted regions (Region 1-5) and Region6 data in NTPI firmware packages.
/// </summary>
internal class NtpiRegionBuilder
{
    private const int NtEncodeHeaderSize = 112;
    private const int RegionBlockHeaderSize = 40;

    private static readonly byte[] ZeroKey32 = new byte[32];
    private static readonly byte[] ZeroIv32 = new byte[32];

    /// <summary>
    /// <para>缓存的 NTENCODE Magic 字节数组，避免每次调用 Encoding.ASCII.GetBytes 分配。</para>
    /// Cached NTENCODE magic byte array, avoiding repeated Encoding.ASCII.GetBytes allocations.
    /// </summary>
    private static readonly byte[] NtEncodeMagic = Encoding.ASCII.GetBytes("NTENCODE");

    /// <summary>
    /// <para>缓存的 NTPI Magic 字节数组，避免每次调用 Encoding.ASCII.GetBytes 分配。</para>
    /// Cached NTPI magic byte array, avoiding repeated Encoding.ASCII.GetBytes allocations.
    /// </summary>
    private static readonly byte[] NtpiMagic = Encoding.ASCII.GetBytes("NTPI");

    /// <summary>
    /// <para>缓存的最小化 XML 数据，避免每次打包调用时重复生成相同的字节数组。</para>
    /// Cached minimal XML data, avoiding repeated generation of identical byte arrays on each pack call.
    /// </summary>
    private static readonly byte[] MetadataPayload = NtpiXmlGenerator.GenerateMinimalXml("metadata");
    private static readonly byte[] PatchPayload = NtpiXmlGenerator.GenerateMinimalXml("patch");
    private static readonly byte[] RawProgramPayload = NtpiXmlGenerator.GenerateMinimalXml("rawprogram");

    private readonly ICryptoProvider _cryptoProvider;

    /// <summary>
    /// <para>使用指定的加密提供者初始化 <see cref="NtpiRegionBuilder"/> 的新实例。</para>
    /// Initializes a new instance of <see cref="NtpiRegionBuilder"/> with the specified crypto provider.
    /// </summary>
    /// <param name="cryptoProvider">
    /// <para>AES-256-CBC 加密解密服务提供者。</para>
    /// The AES-256-CBC encryption and decryption service provider.
    /// </param>
    public NtpiRegionBuilder(ICryptoProvider cryptoProvider)
    {
        _cryptoProvider = cryptoProvider ?? throw new ArgumentNullException(nameof(cryptoProvider));
    }

    /// <summary>
    /// <para>区域构建结果，包含 NtpiHeader、加密区域数据和 Region6 数据。</para>
    /// Region building result, containing NtpiHeader, encrypted region data, and Region6 data.
    /// </summary>
    public readonly struct BuildResult
    {
        /// <summary>
        /// <para>NTPI 文件头。</para>
        /// The NTPI file header.
        /// </summary>
        public NtpiHeader Header { get; init; }

        /// <summary>
        /// <para>加密后的区域数据数组（Region 1-5）。</para>
        /// Array of encrypted region data (Region 1-5).
        /// </summary>
        public byte[][] EncryptedRegions { get; init; }

        /// <summary>
        /// <para>Region6 的原始数据。</para>
        /// The raw Region6 data.
        /// </summary>
        public byte[] Region6Data { get; init; }

        /// <summary>
        /// <para>Region6 数据的有效长度。</para>
        /// The valid length of Region6 data.
        /// </summary>
        public int Region6Length { get; init; }
    }

    /// <summary>
    /// <para>将处理后的文件数据组装为 Region6 流，并构建所有加密区域。</para>
    /// Assembles processed file data into a Region6 stream and builds all encrypted regions.
    /// </summary>
    /// <param name="processedResults">
    /// <para>文件处理结果数组。</para>
    /// The array of file processing results.
    /// </param>
    /// <param name="fileCount">
    /// <para>文件总数。</para>
    /// The total number of files.
    /// </param>
    /// <param name="keyMap">
    /// <para>KeyMap 数据。</para>
    /// The KeyMap data.
    /// </param>
    /// <param name="versionKeys">
    /// <para>版本密钥字典。</para>
    /// The version key dictionary.
    /// </param>
    /// <param name="major">
    /// <para>主版本号。</para>
    /// The major version number.
    /// </param>
    /// <param name="minor">
    /// <para>次版本号。</para>
    /// The minor version number.
    /// </param>
    /// <param name="patch">
    /// <para>修订版本号。</para>
    /// The patch version number.
    /// </param>
    /// <param name="customRegionPayloads">
    /// <para>自定义区域载荷字典（可选）。</para>
    /// Custom region payload dictionary (optional).
    /// </param>
    /// <param name="progress">
    /// <para>打包进度报告器（可选）。</para>
    /// The pack progress reporter (optional).
    /// </param>
    /// <returns>
    /// <para>包含完整构建结果的 <see cref="BuildResult"/>。</para>
    /// A <see cref="BuildResult"/> containing the complete build result.
    /// </returns>
    public BuildResult BuildRegions(
        NtpiFileProcessor.ProcessedFile?[] processedResults,
        int fileCount,
        byte[] keyMap,
        Dictionary<int, NtpiVersionKey> versionKeys,
        ulong major,
        ulong minor,
        ulong patch,
        Dictionary<RegionType, byte[]>? customRegionPayloads,
        IProgress<NtpiPackProgress>? progress)
    {
        // Assemble Region6 from processed results
        var processedEntries = new List<FileEntry>();
        byte[] encodeHeaderBuffer = ArrayPool<byte>.Shared.Rent(NtEncodeHeaderSize);
        try
        {
            long estimatedRegion6Size = 0;
            for (int i = 0; i < fileCount; i++)
            {
                var r = processedResults[i];
                if (r != null)
                    estimatedRegion6Size += 112 + r.Value.Encrypted.Length;
            }
            using var region6Stream = new MemoryStream((int)estimatedRegion6Size);

            for (int i = 0; i < fileCount; i++)
            {
                if (processedResults[i] == null)
                    continue;

                var result = processedResults[i]!.Value;

                long fileOffset = region6Stream.Position;

                var encodeHeader = new NtEncodeHeader
                {
                    Magic = NtEncodeMagic,
                    PrimaryType = 1,
                    CompressSubtype = 1,
                    EncryptSubtype = 1,
                    Padding = 0,
                    ProcessedSize = result.ProcessedSize,
                    OriginalSize = (ulong)result.Encrypted.Length,
                    Key = ZeroKey32,
                    Iv = ZeroIv32,
                    KeySize = 32,
                    IvSize = 16
                };

                StructHelper.WriteNtEncodeHeader(encodeHeader, encodeHeaderBuffer);
                region6Stream.Write(encodeHeaderBuffer, 0, NtEncodeHeaderSize);
                region6Stream.Write(result.Encrypted, 0, result.Encrypted.Length);

                long totalLength = region6Stream.Position - fileOffset;

                processedEntries.Add(new FileEntry
                {
                    Name = result.Name,
                    OriginalLength = result.DataLength,
                    Length = totalLength,
                    FileSha256Hash = result.Sha256Hash,
                    KeyIndex = result.KeyIndex,
                    Offset = fileOffset
                });
            }

            byte[] region6Data = region6Stream.GetBuffer();
            int region6Length = (int)region6Stream.Length;

            // Generate metadata region payloads
            byte[] fileIndexPayload = NtpiXmlGenerator.GenerateFileIndexXml(processedEntries);

            byte[] metadataPayload = customRegionPayloads != null && customRegionPayloads.TryGetValue(RegionType.Metadata, out var customMeta)
                ? customMeta : MetadataPayload;
            byte[] patchPayload = customRegionPayloads != null && customRegionPayloads.TryGetValue(RegionType.Patch, out var customPatch)
                ? customPatch : PatchPayload;
            byte[] rawProgramPayload = customRegionPayloads != null && customRegionPayloads.TryGetValue(RegionType.RawProgram, out var customRaw)
                ? customRaw : RawProgramPayload;

            var regionPayloads = new (RegionType Type, byte[] Payload)[]
            {
                (RegionType.Metadata, metadataPayload),
                (RegionType.Patch, patchPayload),
                (RegionType.RawProgram, rawProgramPayload),
                (RegionType.KeyMap, keyMap),
                (RegionType.FileIndex, fileIndexPayload)
            };

            // Build and encrypt regions 1-5
            var encryptedSizes = new int[5];
            var finalEncryptedRegions = new byte[5][];
            byte[] blockHeaderBuffer = ArrayPool<byte>.Shared.Rent(RegionBlockHeaderSize);
            try
            {
                for (int i = 0; i < 5; i++)
                {
                    encryptedSizes[i] = NtpiPaddingHelper.CalculatePaddedSize(RegionBlockHeaderSize + regionPayloads[i].Payload.Length);
                }

                for (int i = 0; i < 5; i++)
                {
                    var (type, payload) = regionPayloads[i];
                    var versionKey = versionKeys[(int)type];

                    RegionHeader nextHeader;
                    if (i < 4)
                    {
                        nextHeader = new RegionHeader
                        {
                            RegionType = (ulong)regionPayloads[i + 1].Type,
                            RegionSize = (ulong)encryptedSizes[i + 1]
                        };
                    }
                    else
                    {
                        nextHeader = new RegionHeader
                        {
                            RegionType = (ulong)RegionType.Region6,
                            RegionSize = (ulong)region6Length
                        };
                    }

                    var blockHeader = new RegionBlockHeader
                    {
                        ThisHeader = new RegionHeader
                        {
                            RegionType = (ulong)type,
                            RegionSize = (ulong)encryptedSizes[i]
                        },
                        NextHeader = nextHeader,
                        RealSize = (ulong)payload.Length
                    };

                    StructHelper.WriteRegionBlockHeader(blockHeader, blockHeaderBuffer);

                    int combinedSize = RegionBlockHeaderSize + payload.Length;
                    byte[] combined = ArrayPool<byte>.Shared.Rent(combinedSize);
                    try
                    {
                        Buffer.BlockCopy(blockHeaderBuffer, 0, combined, 0, RegionBlockHeaderSize);
                        Buffer.BlockCopy(payload, 0, combined, RegionBlockHeaderSize, payload.Length);

                        byte[] padded = NtpiPaddingHelper.PadToBlockSize(combined, combinedSize);
                        finalEncryptedRegions[i] = _cryptoProvider.Encrypt(padded, versionKey.Key, versionKey.Iv);
                    }
                    finally
                    {
                        ArrayPool<byte>.Shared.Return(combined);
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(blockHeaderBuffer);
            }

            // Build NtpiHeader
            var ntpiHeader = new NtpiHeader
            {
                Magic = NtpiMagic,
                Padding = 0,
                VersionMajor = major,
                VersionMinor = minor,
                VersionPatch = patch,
                FirstRegionHeader = new RegionHeader
                {
                    RegionType = (ulong)RegionType.Metadata,
                    RegionSize = (ulong)encryptedSizes[0]
                }
            };

            return new BuildResult
            {
                Header = ntpiHeader,
                EncryptedRegions = finalEncryptedRegions,
                Region6Data = region6Data,
                Region6Length = region6Length
            };
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(encodeHeaderBuffer);
        }
    }
}
