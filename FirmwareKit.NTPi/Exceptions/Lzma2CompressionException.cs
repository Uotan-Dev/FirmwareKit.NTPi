namespace FirmwareKit.NTPi.Exceptions
{
    /// <summary>
    /// <para>当 LZMA2 压缩或解压操作失败时抛出的异常。</para>
    /// Exception thrown when LZMA2 compression or decompression operations fail.
    /// </summary>
    [Serializable]
    public class Lzma2CompressionException : NtpiException
    {
        /// <summary>
        /// <para>使用序列化数据初始化 <see cref="Lzma2CompressionException"/> 类的新实例。</para>
        /// Initializes a new instance of the <see cref="Lzma2CompressionException"/> class with serialized data.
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
        protected Lzma2CompressionException(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
            : base(info, context)
        {
        }
#pragma warning restore SYSLIB0051

        /// <summary>
        /// <para>使用指定的错误消息初始化 <see cref="Lzma2CompressionException"/> 类的新实例。</para>
        /// Initializes a new instance of the <see cref="Lzma2CompressionException"/> class with a specified error message.
        /// </summary>
        /// <param name="message">
        /// <para>描述压缩或解压错误的错误消息。</para>
        /// The error message that describes the compression or decompression error.
        /// </param>
        public Lzma2CompressionException(string message)
            : base(message)
        {
        }

        /// <summary>
        /// <para>使用指定的错误消息和内部异常初始化 <see cref="Lzma2CompressionException"/> 类的新实例。</para>
        /// Initializes a new instance of the <see cref="Lzma2CompressionException"/> class with a specified error message and inner exception.
        /// </summary>
        /// <param name="message">
        /// <para>描述压缩或解压错误的错误消息。</para>
        /// The error message that describes the compression or decompression error.
        /// </param>
        /// <param name="innerException">
        /// <para>导致当前异常的异常。</para>
        /// The exception that is the cause of the current exception.
        /// </param>
        public Lzma2CompressionException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
