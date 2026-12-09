namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>論理的な終端の後ろに残ったバイト列の種類</summary>
    public enum TailKind
    {
        None,
        /// <summary>短い内容で上書きしたときに残った、前の内容の末尾 (形式の終端で終わる)</summary>
        StaleOverwrite,
        Unknown,
    }

    public readonly struct ParseResult<T>
    {
        /// <summary>失敗時は default</summary>
        public T Value { get; }
        /// <summary>成功時は null</summary>
        public string Error { get; }
        public bool Ok => Error == null;
        public TailKind Tail { get; }
        public int TailBytes { get; }

        private ParseResult(T value, string error, TailKind tail, int tailBytes)
        {
            Value = value;
            Error = error;
            Tail = tail;
            TailBytes = tailBytes;
        }

        internal static ParseResult<T> Success(T value, byte[] data, int end, byte[] terminator)
        {
            return new ParseResult<T>(value, null, TailClassifier.Classify(data, end, terminator), data.Length - end);
        }

        internal static ParseResult<T> Failure(string error)
        {
            return new ParseResult<T>(default, error, TailKind.None, 0);
        }
    }
}
