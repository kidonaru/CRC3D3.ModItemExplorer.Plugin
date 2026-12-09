namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class TailClassifier
    {
        /// <summary>.mate と .model の終端。BinaryWriter.Write("end") の長さ付き文字列</summary>
        public static readonly byte[] EndString = { 3, (byte)'e', (byte)'n', (byte)'d' };

        /// <summary>.menu の終端。引数の数 0</summary>
        public static readonly byte[] ZeroByte = { 0 };

        /// <summary>
        /// data[end..] を分類する。残りが形式の終端 (terminator) か、その末尾の一部で終わるなら上書きの残り。
        /// terminator が null の形式 (終端の印が無い形式) では、残りは常に Unknown
        /// </summary>
        public static TailKind Classify(byte[] data, int end, byte[] terminator)
        {
            var tail = data.Length - end;
            if (tail <= 0)
                return TailKind.None;
            if (terminator == null)
                return TailKind.Unknown;
            var n = tail < terminator.Length ? tail : terminator.Length;
            for (var i = 1; i <= n; i++)
            {
                if (data[data.Length - i] != terminator[terminator.Length - i])
                    return TailKind.Unknown;
            }
            return TailKind.StaleOverwrite;
        }
    }
}
