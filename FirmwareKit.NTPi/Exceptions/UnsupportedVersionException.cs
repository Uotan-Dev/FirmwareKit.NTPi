namespace FirmwareKit.NTPi.Exceptions
{
    /// <summary>
    /// <para>当 NTPI 文件版本不受支持时抛出的异常。</para>
    /// Exception thrown when the NTPI file version is not supported.
    /// </summary>
    [Serializable]
    public class UnsupportedVersionException : NtpiException
    {
        /// <summary>
        /// <para>获取不受支持的主版本号。</para>
        /// Gets the unsupported major version number.
        /// </summary>
        public ulong Major { get; }

        /// <summary>
        /// <para>获取不受支持的次版本号。</para>
        /// Gets the unsupported minor version number.
        /// </summary>
        public ulong Minor { get; }

        /// <summary>
        /// <para>获取不受支持的补丁版本号。</para>
        /// Gets the unsupported patch version number.
        /// </summary>
        public ulong Patch { get; }

        /// <summary>
        /// <para>使用序列化数据初始化 <see cref="UnsupportedVersionException"/> 类的新实例。</para>
        /// Initializes a new instance of the <see cref="UnsupportedVersionException"/> class with serialized data.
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
        protected UnsupportedVersionException(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
            : base(info, context)
        {
            Major = info.GetUInt64(nameof(Major));
            Minor = info.GetUInt64(nameof(Minor));
            Patch = info.GetUInt64(nameof(Patch));
        }
#pragma warning restore SYSLIB0051

        /// <summary>
        /// <para>使用指定的版本号初始化 <see cref="UnsupportedVersionException"/> 类的新实例。</para>
        /// Initializes a new instance of the <see cref="UnsupportedVersionException"/> class with the specified version numbers.
        /// </summary>
        /// <param name="major">
        /// <para>主版本号。</para>
        /// The major version number.
        /// </param>
        /// <param name="minor">
        /// <para>次版本号。</para>
        /// The minor version number.
        /// </param>
        /// <param name="patch">
        /// <para>补丁版本号。</para>
        /// The patch version number.
        /// </param>
        public UnsupportedVersionException(ulong major, ulong minor, ulong patch)
            : base($"Unsupported NTPI version: {major}.{minor}.{patch}")
        {
            Major = major;
            Minor = minor;
            Patch = patch;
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
            info.AddValue(nameof(Major), Major);
            info.AddValue(nameof(Minor), Minor);
            info.AddValue(nameof(Patch), Patch);
        }
#pragma warning restore SYSLIB0051, CS0672
    }
}
