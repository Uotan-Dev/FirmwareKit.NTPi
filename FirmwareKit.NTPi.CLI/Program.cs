using FirmwareKit.NTPi.Compression;
using FirmwareKit.NTPi.Crypto;
using FirmwareKit.NTPi.Exceptions;
using FirmwareKit.NTPi.Helpers;
using FirmwareKit.NTPi.Models;
using System.Text;

namespace FirmwareKit.NTPi.CLI;

/// <summary>
/// <para>NTPI 固件包命令行工具的入口点，提供解包、打包和信息查看功能。</para>
/// Entry point for the NTPI firmware package CLI tool, providing unpack, pack, and info capabilities.
/// </summary>
internal static class Program
{
    /// <summary>
    /// <para>应用程序的主入口点，解析命令行参数并执行相应的操作。</para>
    /// The main entry point of the application, parsing command-line arguments and executing the corresponding operation.
    /// </summary>
    /// <param name="args">
    /// <para>命令行参数数组。</para>
    /// The command-line arguments array.
    /// </param>
    /// <returns>
    /// <para>进程退出代码：0 表示成功，1 表示已知错误，2 表示用法错误。</para>
    /// The process exit code: 0 for success, 1 for known errors, 2 for usage errors.
    /// </returns>
    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintHelp();
            return 2;
        }

        string command = args[0].ToLowerInvariant();

        try
        {
            switch (command)
            {
                case "unpack":
                case "u":
                    return RunUnpack(args[1..]);

                case "pack":
                case "p":
                    return RunPack(args[1..]);

                case "info":
                case "i":
                    return RunInfo(args[1..]);

                case "test":
                case "t":
                    return RunTest(args[1..]);

                case "help":
                case "h":
                case "--help":
                case "-h":
                    PrintHelp();
                    return 0;

                default:
                    Console.Error.WriteLine($"Unknown command: {command}");
                    Console.Error.WriteLine("Run 'ntpi help' for usage information.");
                    return 2;
            }
        }
        catch (NtpiException ex)
        {
            Console.Error.WriteLine($"Error: {FormatNtpiError(ex)}");
            return 1;
        }
        catch (FileNotFoundException ex)
        {
            Console.Error.WriteLine($"Error: File not found - {ex.FileName ?? ex.Message}");
            return 1;
        }
        catch (DirectoryNotFoundException ex)
        {
            Console.Error.WriteLine($"Error: Directory not found - {ex.Message}");
            return 1;
        }
        catch (UnauthorizedAccessException ex)
        {
            Console.Error.WriteLine($"Error: Access denied - {ex.Message}");
            return 1;
        }
        catch (IOException ex)
        {
            Console.Error.WriteLine($"Error: I/O error - {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
    }

    /// <summary>
    /// <para>执行解包命令，将 NTPI 固件包解包到指定目录。</para>
    /// Executes the unpack command, unpacking an NTPI firmware package to the specified directory.
    /// </summary>
    /// <param name="args">
    /// <para>命令参数：第一个为输入文件路径，第二个（可选）为输出目录。</para>
    /// Command arguments: first is the input file path, second (optional) is the output directory.
    /// </param>
    /// <returns>
    /// <para>进程退出代码。</para>
    /// The process exit code.
    /// </returns>
    private static int RunUnpack(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Error: Missing input file path.");
            Console.Error.WriteLine("Usage: ntpi unpack <input.ntpi> [output_dir]");
            return 2;
        }

        string inputPath = args[0];
        string outputDir = args.Length > 1 ? args[1] : "output";

        Console.WriteLine($"Unpacking {inputPath} to {outputDir}/...");

        using var reader = CreateReader();
        int extractedCount = 0;

        reader.Unpack(inputPath, outputDir, new Progress<NtpiExtractionProgress>(p =>
        {
            if (p.TotalFiles > 0 && !string.IsNullOrEmpty(p.CurrentFileName))
            {
                Console.WriteLine($"Extracting files: {p.CompletedFiles + 1}/{p.TotalFiles} {p.CurrentFileName}");
            }
        }));

        // Count extracted files
        string extractedDir = Path.Combine(outputDir, "extracted_files");
        if (Directory.Exists(extractedDir))
        {
            extractedCount = Directory.GetFiles(extractedDir, "*", SearchOption.AllDirectories).Length;
        }

        Console.WriteLine($"Done! Extracted {extractedCount} files to {extractedDir}/");
        return 0;
    }

    /// <summary>
    /// <para>执行打包命令，将指定目录的文件打包为 NTPI 固件包。</para>
    /// Executes the pack command, packing files from the specified directory into an NTPI firmware package.
    /// </summary>
    /// <param name="args">
    /// <para>命令参数：第一个为输入目录路径，第二个（可选）为输出文件路径，以及可选的 --version 标志。</para>
    /// Command arguments: first is the input directory path, second (optional) is the output file path, and an optional --version flag.
    /// </param>
    /// <returns>
    /// <para>进程退出代码。</para>
    /// The process exit code.
    /// </returns>
    private static int RunPack(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Error: Missing input directory path.");
            Console.Error.WriteLine("Usage: ntpi pack <input_dir> [output.ntpi] [--version x.y.z]");
            return 2;
        }

        string inputDir = args[0];
        string outputFile = "output.ntpi";
        ulong major = 1, minor = 3, patch = 0;

        // Parse remaining arguments
        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] == "--version" && i + 1 < args.Length)
            {
                i++;
                if (!TryParseVersion(args[i], out major, out minor, out patch))
                {
                    Console.Error.WriteLine($"Error: Invalid version format '{args[i]}'. Expected format: x.y.z");
                    return 2;
                }
            }
            else if (!args[i].StartsWith("--"))
            {
                outputFile = args[i];
            }
        }

        Console.WriteLine($"Packing {inputDir}/ to {outputFile}...");

        using var writer = CreateWriter();
        writer.Pack(inputDir, outputFile, major, minor, patch);

        Console.WriteLine($"Done! Created {outputFile}");
        return 0;
    }

    /// <summary>
    /// <para>执行信息查看命令，显示 NTPI 固件包的详细信息。</para>
    /// Executes the info command, displaying detailed information about an NTPI firmware package.
    /// </summary>
    /// <param name="args">
    /// <para>命令参数：第一个为输入文件路径。</para>
    /// Command arguments: first is the input file path.
    /// </param>
    /// <returns>
    /// <para>进程退出代码。</para>
    /// The process exit code.
    /// </returns>
    private static int RunInfo(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Error: Missing input file path.");
            Console.Error.WriteLine("Usage: ntpi info <input.ntpi>");
            return 2;
        }

        string inputPath = args[0];

        using var reader = CreateReader();
        var info = reader.ReadInfo(inputPath);

        Console.WriteLine("NTPI Firmware Package Info");
        Console.WriteLine($"  Version: {info.MajorVersion}.{info.MinorVersion}.{info.PatchVersion}");
        Console.WriteLine("  Regions:");
        for (int i = 0; i < info.Regions.Count; i++)
        {
            var region = info.Regions[i];
            string regionName = region.Type.GetRegionName();
            Console.WriteLine($"    [{(int)region.Type}] {regionName} ({region.Size} bytes)");
        }

        Console.WriteLine($"  Files: {info.FileEntries.Count}");
        foreach (var entry in info.FileEntries)
        {
            Console.WriteLine($"    - {entry.Name} ({entry.OriginalLength} bytes)");
        }

        return 0;
    }

    /// <summary>
    /// <para>显示帮助信息，包括所有可用命令和示例。</para>
    /// Displays help information, including all available commands and examples.
    /// </summary>
    private static void PrintHelp()
    {
        Console.WriteLine("FirmwareKit.NTPi - NTPI Firmware Package Tool");
        Console.WriteLine();
        Console.WriteLine("Usage: ntpi <command> [arguments]");
        Console.WriteLine();
        Console.WriteLine("Commands:");
        Console.WriteLine("  unpack <input.ntpi> [output_dir]   Unpack an NTPI firmware package");
        Console.WriteLine("  pack <input_dir> [output.ntpi]     Pack files into an NTPI firmware package");
        Console.WriteLine("  info <input.ntpi>                  Display NTPI file information");
        Console.WriteLine("  test <input.ntpi>                  Run self-test on an NTPI firmware package");
        Console.WriteLine("  help                               Show this help message");
        Console.WriteLine();
        Console.WriteLine("Aliases: u=unpack, p=pack, i=info, t=test, h=help");
        Console.WriteLine();
        Console.WriteLine("Examples:");
        Console.WriteLine("  ntpi unpack firmware.ntpi");
        Console.WriteLine("  ntpi unpack firmware.ntpi ./output");
        Console.WriteLine("  ntpi pack ./firmware_files output.ntpi");
        Console.WriteLine("  ntpi info firmware.ntpi");
        Console.WriteLine("  ntpi test firmware.ntpi");
    }

    /// <summary>
    /// <para>执行自测命令，对指定的 NTPI 固件包文件执行完整的逻辑自测流程。</para>
    /// Executes the self-test command, running a complete logical self-test on the specified NTPI firmware package file.
    /// </summary>
    /// <param name="args">
    /// <para>命令参数：第一个为 NTPI 文件路径。</para>
    /// Command arguments: first is the NTPI file path.
    /// </param>
    /// <returns>
    /// <para>进程退出代码：0 表示所有测试通过，1 表示存在测试失败。</para>
    /// The process exit code: 0 if all tests pass, 1 if any test fails.
    /// </returns>
    private static int RunTest(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Error: Missing input file path.");
            Console.Error.WriteLine("Usage: ntpi test <input.ntpi>");
            return 2;
        }

        string inputPath = args[0];

        if (!File.Exists(inputPath))
        {
            Console.Error.WriteLine($"Error: File not found - {inputPath}");
            return 2;
        }

        Console.WriteLine($"Running self-test on: {inputPath}");
        Console.WriteLine(new string('=', 60));

        int totalTests = 0;
        int passedTests = 0;
        int failedTests = 0;
        var failures = new List<(string TestName, string Details)>();

        // Test 1: ReadInfo
        totalTests++;
        Console.Write($"[1/{5}] ReadInfo... ");
        NtpiFileInfo? fileInfo = null;
        try
        {
            using var reader = CreateReader();
            fileInfo = reader.ReadInfo(inputPath);

            if (fileInfo == null)
                throw new InvalidOperationException("ReadInfo returned null.");

            if (fileInfo.Regions.Count == 0)
                throw new InvalidOperationException("No regions found in the NTPI file.");

            passedTests++;
            Console.WriteLine("PASSED");
            Console.WriteLine($"       Version: {fileInfo.MajorVersion}.{fileInfo.MinorVersion}.{fileInfo.PatchVersion}, Regions: {fileInfo.Regions.Count}, Files: {fileInfo.FileEntries.Count}");
        }
        catch (Exception ex)
        {
            failedTests++;
            string detail = FormatTestFailure("ReadInfo", ex,
                expected: "Valid NtpiFileInfo with regions",
                actual: ex.Message,
                input: inputPath);
            failures.Add(("ReadInfo", detail));
            Console.WriteLine("FAILED");
            Console.WriteLine($"       {detail}");
        }

        // Test 2: ReadInfoAsync
        totalTests++;
        Console.Write($"[2/{5}] ReadInfoAsync... ");
        try
        {
            using var reader = CreateReader();
            var asyncInfo = reader.ReadInfoAsync(inputPath).GetAwaiter().GetResult();

            if (asyncInfo == null)
                throw new InvalidOperationException("ReadInfoAsync returned null.");

            if (fileInfo != null && (asyncInfo.MajorVersion != fileInfo.MajorVersion ||
                asyncInfo.MinorVersion != fileInfo.MinorVersion ||
                asyncInfo.FileEntries.Count != fileInfo.FileEntries.Count))
            {
                throw new InvalidOperationException(
                    $"Async result differs from sync. " +
                    $"Sync: v{fileInfo.MajorVersion}.{fileInfo.MinorVersion} files={fileInfo.FileEntries.Count}, " +
                    $"Async: v{asyncInfo.MajorVersion}.{asyncInfo.MinorVersion} files={asyncInfo.FileEntries.Count}");
            }

            passedTests++;
            Console.WriteLine("PASSED");
        }
        catch (Exception ex)
        {
            failedTests++;
            string detail = FormatTestFailure("ReadInfoAsync", ex,
                expected: "Async result matching sync ReadInfo",
                actual: ex.Message,
                input: inputPath);
            failures.Add(("ReadInfoAsync", detail));
            Console.WriteLine("FAILED");
            Console.WriteLine($"       {detail}");
        }

        // Test 3: Parse
        totalTests++;
        Console.Write($"[3/{5}] Parse... ");
        NtpiParsedFile? parsedFile = null;
        try
        {
            using var reader = CreateReader();
            parsedFile = reader.Parse(inputPath);

            if (parsedFile == null)
                throw new InvalidOperationException("Parse returned null.");

            if (parsedFile.Regions.Count == 0)
                throw new InvalidOperationException("No regions parsed from the NTPI file.");

            if (parsedFile.FileEntries.Count > 0 && parsedFile.ExtractedFiles.Count != parsedFile.FileEntries.Count)
                throw new InvalidOperationException(
                    $"File count mismatch: FileEntries={parsedFile.FileEntries.Count}, ExtractedFiles={parsedFile.ExtractedFiles.Count}");

            passedTests++;
            Console.WriteLine("PASSED");
            Console.WriteLine($"       Regions: {parsedFile.Regions.Count}, Files: {parsedFile.ExtractedFiles.Count}");
        }
        catch (Exception ex)
        {
            failedTests++;
            string detail = FormatTestFailure("Parse", ex,
                expected: "Valid NtpiParsedFile with all files extracted",
                actual: ex.Message,
                input: inputPath);
            failures.Add(("Parse", detail));
            Console.WriteLine("FAILED");
            Console.WriteLine($"       {detail}");
        }

        // Test 4: Unpack + Repack Round-Trip
        totalTests++;
        Console.Write($"[4/{5}] Unpack + Repack Round-Trip... ");
        string? tempDir = null;
        try
        {
            tempDir = Path.Combine(Path.GetTempPath(), $"NTPi_Test_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);

            // Unpack
            using (var reader = CreateReader())
            {
                reader.Unpack(inputPath, tempDir);
            }

            string extractedDir = Path.Combine(tempDir, "extracted_files");
            if (!Directory.Exists(extractedDir))
                throw new InvalidOperationException("Unpack did not create extracted_files directory.");

            int unpackedFileCount = Directory.GetFiles(extractedDir, "*", SearchOption.AllDirectories).Length;
            if (unpackedFileCount == 0 && fileInfo?.FileEntries.Count > 0)
                throw new InvalidOperationException(
                    $"Unpack produced 0 files, but FileIndex lists {fileInfo.FileEntries.Count} entries.");

            // Repack
            string repackedPath = Path.Combine(tempDir, "repacked.ntpi");
            using (var writer = CreateWriter())
            {
                writer.Pack(extractedDir, repackedPath);
            }

            if (!File.Exists(repackedPath))
                throw new InvalidOperationException("Repack did not create output file.");

            // Verify repacked file is readable
            using (var reader2 = CreateReader())
            {
                var repackInfo = reader2.ReadInfo(repackedPath);
                if (repackInfo.FileEntries.Count != unpackedFileCount)
                    throw new InvalidOperationException(
                        $"Repacked file entry count mismatch: original={unpackedFileCount}, repacked={repackInfo.FileEntries.Count}");
            }

            passedTests++;
            Console.WriteLine("PASSED");
            Console.WriteLine($"       Unpacked {unpackedFileCount} files, repacked and verified");
        }
        catch (Exception ex)
        {
            failedTests++;
            string detail = FormatTestFailure("Unpack+Repack Round-Trip", ex,
                expected: "Successful unpack, repack, and verification",
                actual: ex.Message,
                input: inputPath);
            failures.Add(("Unpack+Repack Round-Trip", detail));
            Console.WriteLine("FAILED");
            Console.WriteLine($"       {detail}");
        }
        finally
        {
            if (tempDir != null && Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, true); } catch { /* ignore cleanup errors */ }
            }
        }

        // Test 5: File Hash Verification
        totalTests++;
        Console.Write($"[5/{5}] File Hash Verification... ");
        try
        {
            if (parsedFile != null && parsedFile.ExtractedFiles.Count > 0)
            {
                int hashVerified = 0;
                int hashMissing = 0;

                foreach (var entry in parsedFile.FileEntries)
                {
                    if (string.IsNullOrEmpty(entry.FileSha256Hash))
                    {
                        hashMissing++;
                        continue;
                    }

                    if (parsedFile.ExtractedFiles.TryGetValue(entry.Name, out byte[]? data))
                    {
                        string actualHash = StructHelper.ComputeSha256Hex(data);
                        if (!string.Equals(actualHash, entry.FileSha256Hash, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException(
                                $"Hash mismatch for '{entry.Name}': " +
                                $"expected={entry.FileSha256Hash}, actual={actualHash}");
                        hashVerified++;
                    }
                }

                passedTests++;
                Console.WriteLine("PASSED");
                Console.WriteLine($"       Verified {hashVerified} file hashes{(
                    hashMissing > 0 ? $", {hashMissing} files had no hash in index" : "")}");
            }
            else
            {
                // No files to verify - consider this a pass (no data to check)
                passedTests++;
                Console.WriteLine("PASSED (no files to verify)");
            }
        }
        catch (Exception ex)
        {
            failedTests++;
            string detail = FormatTestFailure("File Hash Verification", ex,
                expected: "All file SHA-256 hashes match the index",
                actual: ex.Message,
                input: inputPath);
            failures.Add(("File Hash Verification", detail));
            Console.WriteLine("FAILED");
            Console.WriteLine($"       {detail}");
        }

        // Summary
        Console.WriteLine(new string('=', 60));
        Console.WriteLine($"Self-Test Results: {passedTests}/{totalTests} passed, {failedTests} failed");

        if (failures.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("FAILURE DETAILS:");
            Console.WriteLine(new string('-', 60));
            for (int i = 0; i < failures.Count; i++)
            {
                Console.WriteLine($"  [{i + 1}] {failures[i].TestName}");
                Console.WriteLine($"      {failures[i].Details}");
                Console.WriteLine();
            }
        }

        return failedTests > 0 ? 1 : 0;
    }

    /// <summary>
    /// <para>格式化测试失败的详细信息，包括输入数据、预期输出、实际输出和调试信息。</para>
    /// Formats detailed test failure information, including input data, expected output, actual output, and debug information.
    /// </summary>
    /// <param name="testName">
    /// <para>测试名称。</para>
    /// The test name.
    /// </param>
    /// <param name="ex">
    /// <para>捕获的异常。</para>
    /// The caught exception.
    /// </param>
    /// <param name="expected">
    /// <para>预期结果描述。</para>
    /// The expected result description.
    /// </param>
    /// <param name="actual">
    /// <para>实际结果描述。</para>
    /// The actual result description.
    /// </param>
    /// <param name="input">
    /// <para>输入数据描述。</para>
    /// The input data description.
    /// </param>
    /// <returns>
    /// <para>格式化后的失败详情字符串。</para>
    /// The formatted failure detail string.
    /// </returns>
    private static string FormatTestFailure(string testName, Exception ex, string expected, string actual, string input)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Test: {testName}");
        sb.AppendLine($"Input: {input}");
        sb.AppendLine($"Expected: {expected}");
        sb.AppendLine($"Actual: {actual}");
        sb.AppendLine($"Exception Type: {ex.GetType().FullName}");
        sb.AppendLine($"Exception Message: {ex.Message}");

        if (ex.InnerException != null)
        {
            sb.AppendLine($"Inner Exception: {ex.InnerException.GetType().FullName}");
            sb.AppendLine($"Inner Message: {ex.InnerException.Message}");
        }

        sb.AppendLine($"Stack Trace: {ex.StackTrace?.Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "N/A"}");

        return sb.ToString().Replace(Environment.NewLine, " ");
    }

    /// <summary>
    /// <para>创建并返回配置好的 <see cref="NtpiReader"/> 实例。</para>
    /// Creates and returns a configured <see cref="NtpiReader"/> instance.
    /// </summary>
    /// <returns>
    /// <para>使用 AES-CBC 加密提供者和 LZMA2 压缩器初始化的 <see cref="NtpiReader"/> 实例。</para>
    /// An <see cref="NtpiReader"/> instance initialized with AES-CBC crypto provider and LZMA2 compressor.
    /// </returns>
    private static NtpiReader CreateReader()
    {
        return new NtpiReader(new AesCbcCryptoProvider(), new Lzma2Compressor());
    }

    /// <summary>
    /// <para>创建并返回配置好的 <see cref="NtpiWriter"/> 实例。</para>
    /// Creates and returns a configured <see cref="NtpiWriter"/> instance.
    /// </summary>
    /// <returns>
    /// <para>使用 AES-CBC 加密提供者和 LZMA2 压缩器初始化的 <see cref="NtpiWriter"/> 实例。</para>
    /// An <see cref="NtpiWriter"/> instance initialized with AES-CBC crypto provider and LZMA2 compressor.
    /// </returns>
    private static NtpiWriter CreateWriter()
    {
        return new NtpiWriter(new AesCbcCryptoProvider(), new Lzma2Compressor());
    }

    /// <summary>
    /// <para>将 NTPI 异常格式化为用户友好的错误消息，不包含堆栈跟踪。</para>
    /// Formats an NTPI exception into a user-friendly error message without a stack trace.
    /// </summary>
    /// <param name="ex">
    /// <para>要格式化的 NTPI 异常。</para>
    /// The NTPI exception to format.
    /// </param>
    /// <returns>
    /// <para>格式化后的错误消息字符串。</para>
    /// The formatted error message string.
    /// </returns>
    private static string FormatNtpiError(NtpiException ex)
    {
        return ex switch
        {
            InvalidFormatException => $"Invalid NTPI file format - {ex.Message}",
            UnsupportedVersionException uv => $"Unsupported NTPI version {uv.Major}.{uv.Minor}.{uv.Patch} - no encryption keys available for this version.",
            IntegrityVerificationException iv => $"Integrity verification failed for '{iv.FileName}' - the file may be corrupted.",
            Lzma2CompressionException => $"Compression error - {ex.Message}",
            _ => ex.Message
        };
    }

    /// <summary>
    /// <para>尝试解析版本字符串（格式为 x.y.z）为主版本号、次版本号和修订版本号。</para>
    /// Attempts to parse a version string (format x.y.z) into major, minor, and patch version numbers.
    /// </summary>
    /// <param name="versionString">
    /// <para>版本字符串，格式为 "x.y.z"。</para>
    /// The version string in "x.y.z" format.
    /// </param>
    /// <param name="major">
    /// <para>解析后的主版本号。</para>
    /// The parsed major version number.
    /// </param>
    /// <param name="minor">
    /// <para>解析后的次版本号。</para>
    /// The parsed minor version number.
    /// </param>
    /// <param name="patch">
    /// <para>解析后的修订版本号。</para>
    /// The parsed patch version number.
    /// </param>
    /// <returns>
    /// <para>如果解析成功返回 true，否则返回 false。</para>
    /// True if parsing succeeded; otherwise, false.
    /// </returns>
    private static bool TryParseVersion(string versionString, out ulong major, out ulong minor, out ulong patch)
    {
        major = 0;
        minor = 0;
        patch = 0;

        if (string.IsNullOrWhiteSpace(versionString))
            return false;

        string[] parts = versionString.Split('.');
        if (parts.Length != 3)
            return false;

        return ulong.TryParse(parts[0], out major)
            && ulong.TryParse(parts[1], out minor)
            && ulong.TryParse(parts[2], out patch);
    }
}
