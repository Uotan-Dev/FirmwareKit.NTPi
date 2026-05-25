using FirmwareKit.NTPi.Compression;
using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Helpers;
using FirmwareKit.NTPi.Models;
using System.Buffers;

namespace FirmwareKit.NTPi.Writer;

/// <summary>
/// <para>处理 NTPI 打包过程中文件的并行压缩和加密操作。</para>
/// Handles parallel compression and encryption of files during NTPI packing.
/// </summary>
internal class NtpiFileProcessor
{
    private const int NtDecompressHeaderSize = 112;

    private readonly ICryptoProvider _cryptoProvider;
    private readonly ILzma2Compressor _compressor;

    /// <summary>
    /// <para>使用指定的加密提供者和压缩器初始化 <see cref="NtpiFileProcessor"/> 的新实例。</para>
    /// Initializes a new instance of <see cref="NtpiFileProcessor"/> with the specified crypto provider and compressor.
    /// </summary>
    /// <param name="cryptoProvider">
    /// <para>AES-256-CBC 加密解密服务提供者。</para>
    /// The AES-256-CBC encryption and decryption service provider.
    /// </param>
    /// <param name="compressor">
    /// <para>LZMA2 压缩解压服务提供者。</para>
    /// The LZMA2 compression and decompression service provider.
    /// </param>
    public NtpiFileProcessor(ICryptoProvider cryptoProvider, ILzma2Compressor compressor)
    {
        _cryptoProvider = cryptoProvider ?? throw new ArgumentNullException(nameof(cryptoProvider));
        _compressor = compressor ?? throw new ArgumentNullException(nameof(compressor));
    }

    /// <summary>
    /// <para>处理单个文件的压缩和加密结果。</para>
    /// Represents the result of processing a single file with compression and encryption.
    /// </summary>
    public readonly struct ProcessedFile
    {
        /// <summary>
        /// <para>加密后的数据。</para>
        /// The encrypted data.
        /// </summary>
        public byte[] Encrypted { get; init; }

        /// <summary>
        /// <para>压缩后去除头部的大小。</para>
        /// The size after compression with header removed.
        /// </summary>
        public ulong ProcessedSize { get; init; }

        /// <summary>
        /// <para>文件名。</para>
        /// The file name.
        /// </summary>
        public string Name { get; init; }

        /// <summary>
        /// <para>原始数据长度。</para>
        /// The original data length.
        /// </summary>
        public int DataLength { get; init; }

        /// <summary>
        /// <para>密钥索引。</para>
        /// The key index.
        /// </summary>
        public int KeyIndex { get; init; }

        /// <summary>
        /// <para>文件的 SHA-256 哈希值。</para>
        /// The SHA-256 hash of the file.
        /// </summary>
        public string Sha256Hash { get; init; }
    }

    /// <summary>
    /// <para>并行处理文件列表，对每个文件执行 LZMA2 压缩和 AES-CBC 加密。</para>
    /// Processes files in parallel, performing LZMA2 compression and AES-CBC encryption on each file.
    /// </summary>
    /// <param name="entryList">
    /// <para>文件条目列表。</para>
    /// The list of file entries.
    /// </param>
    /// <param name="fileData">
    /// <para>文件名到文件字节数据的映射字典。</para>
    /// The dictionary mapping file names to file byte data.
    /// </param>
    /// <param name="keyMapProvider">
    /// <para>KeyMap 密钥提供者。</para>
    /// The KeyMap key provider.
    /// </param>
    /// <param name="zeroIv">
    /// <para>零初始化向量。</para>
    /// The zero initialization vector.
    /// </param>
    /// <param name="keyIndices">
    /// <para>预计算的密钥索引数组。</para>
    /// Pre-computed key index array.
    /// </param>
    /// <param name="maxDegreeOfParallelism">
    /// <para>并行处理的最大度数。</para>
    /// The maximum degree of parallelism.
    /// </param>
    /// <param name="progress">
    /// <para>打包进度报告器（可选）。</para>
    /// The pack progress reporter (optional).
    /// </param>
    /// <returns>
    /// <para>处理结果数组，与输入条目列表一一对应，未找到数据的条目为 null。</para>
    /// Array of processing results, one-to-one with the input entry list. Entries without data are null.
    /// </returns>
    public ProcessedFile?[] ProcessFiles(
        List<FileEntry> entryList,
        Dictionary<string, byte[]> fileData,
        KeyMapKeyProvider keyMapProvider,
        byte[] zeroIv,
        int[] keyIndices,
        int maxDegreeOfParallelism,
        IProgress<NtpiPackProgress>? progress)
    {
        int fileCount = entryList.Count;
        var processedResults = new ProcessedFile?[fileCount];
        int completedFiles = 0;
        object progressLock = new object();

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxDegreeOfParallelism > 0 ? maxDegreeOfParallelism : 1
        };

        Parallel.For(0, fileCount, parallelOptions,
            () => ArrayPool<byte>.Shared.Rent(32),
            (i, state, localKeyBuffer) =>
            {
                var entry = entryList[i];
                if (!fileData.TryGetValue(entry.Name, out var data))
                    return localKeyBuffer;

                string sha256Hash = StructHelper.ComputeSha256Hex(data);
                byte[] compressed = _compressor.Compress(data, (ulong)data.Length);
                ulong processedSize = (ulong)(compressed.Length - NtDecompressHeaderSize);

                int keyIndex = keyIndices[i];
                keyMapProvider.GetKey(keyIndex, 0, localKeyBuffer);
                byte[] encrypted = _cryptoProvider.Encrypt(compressed, localKeyBuffer, zeroIv);

                processedResults[i] = new ProcessedFile
                {
                    Encrypted = encrypted,
                    ProcessedSize = processedSize,
                    Name = entry.Name,
                    DataLength = data.Length,
                    KeyIndex = keyIndex,
                    Sha256Hash = sha256Hash
                };

                int completed;
                lock (progressLock)
                {
                    completedFiles++;
                    completed = completedFiles;
                }

                progress?.Report(new NtpiPackProgress
                {
                    TotalFiles = fileCount,
                    CompletedFiles = completed,
                    CurrentFileName = entry.Name,
                    Phase = NtpiPackPhase.ProcessingFiles
                });

                return localKeyBuffer;
            },
            localKeyBuffer =>
            {
                ArrayPool<byte>.Shared.Return(localKeyBuffer);
            });

        return processedResults;
    }
}
