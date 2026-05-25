namespace FirmwareKit.NTPi.Exceptions
{
    /// <summary>
    /// <para>当文件完整性验证失败时抛出的异常。</para>
    /// Exception thrown when file integrity verification fails.
    /// </summary>
    [Serializable]
    public class IntegrityVerificationException : NtpiException
    {
        /// <summary>
        /// <para>获取验证失败的文件名称。</para>
        /// Gets the name of the file that failed verification.
        /// </summary>
        public string FileName { get; }

        /// <summary>
        /// <para>获取预期的哈希值。</para>
        /// Gets the expected hash value.
        /// </summary>
        public string ExpectedHash { get; }

        /// <summary>
        /// <para>获取实际的哈希值。</para>
        /// Gets the actual hash value.
        /// </summary>
        public string ActualHash { get; }

        /// <summary>
        /// <para>使用序列化数据初始化 <see cref="IntegrityVerificationException"/> 类的新实例。</para>
        /// Initializes a new instance of the <see cref="IntegrityVerificationException"/> class with serialized data.
        /// </summary>
        /// <param name="info">
        /// <para>包含序列化对象数据的对象。</para>
        /// The object that holds the serialized object data.
        /// </param>
        /// <param name="context">
        /// <para>有关源或目标的上下文信息。</para>
        /// The contextual information about the source or destination.
        /// </param>
#pragma warning disable SYSLIB0051 // Serialization API is obsolete in .NET 10+ but required for .NET Standard 2.0 compatibility
        protected IntegrityVerificationException(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
            : base(info, context)
        {
            FileName = info.GetString(nameof(FileName)) ?? string.Empty;
            ExpectedHash = info.GetString(nameof(ExpectedHash)) ?? string.Empty;
            ActualHash = info.GetString(nameof(ActualHash)) ?? string.Empty;
        }
#pragma warning restore SYSLIB0051

        /// <summary>
        /// <para>使用指定的文件名、预期哈希值和实际哈希值初始化 <see cref="IntegrityVerificationException"/> 类的新实例。</para>
        /// Initializes a new instance of the <see cref="IntegrityVerificationException"/> class with the specified file name, expected hash, and actual hash.
        /// </summary>
        /// <param name="fileName">
        /// <para>验证失败的文件名称。</para>
        /// The name of the file that failed verification.
        /// </param>
        /// <param name="expectedHash">
        /// <para>预期的哈希值。</para>
        /// The expected hash value.
        /// </param>
        /// <param name="actualHash">
        /// <para>实际的哈希值。</para>
        /// The actual hash value.
        /// </param>
        public IntegrityVerificationException(string fileName, string expectedHash, string actualHash)
            : base($"Integrity verification failed for '{fileName}': expected hash {expectedHash}, got {actualHash}")
        {
            FileName = fileName;
            ExpectedHash = expectedHash;
            ActualHash = actualHash;
        }

        /// <summary>
        /// <para>设置有关异常的序列化信息。</para>
        /// Sets the serialization information about the exception.
        /// </summary>
        /// <param name="info">
        /// <para>包含序列化对象数据的对象。</para>
        /// The object that holds the serialized object data.
        /// </param>
        /// <param name="context">
        /// <para>有关源或目标的上下文信息。</para>
        /// The contextual information about the source or destination.
        /// </param>
#pragma warning disable SYSLIB0051, CS0672 // Serialization API is obsolete in .NET 10+ but required for .NET Standard 2.0 compatibility
        public override void GetObjectData(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
        {
            base.GetObjectData(info, context);
            info.AddValue(nameof(FileName), FileName);
            info.AddValue(nameof(ExpectedHash), ExpectedHash);
            info.AddValue(nameof(ActualHash), ActualHash);
        }
#pragma warning restore SYSLIB0051, CS0672
    }
}
