namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class TailClassifier
    {
        // BinaryWriter.Write("end") の長さ付き文字列
        private static readonly byte[] EndMarker = { 3, (byte)'e', (byte)'n', (byte)'d' };

        /// <summary>data[end..] を分類する。残りが `end` の長さ付き文字列か、その末尾の一部で終わるなら上書きの残り</summary>
        public static TailKind Classify(byte[] data, int end)
        {
            var tail = data.Length - end;
            if (tail <= 0)
                return TailKind.None;
            var n = tail < EndMarker.Length ? tail : EndMarker.Length;
            for (var i = 1; i <= n; i++)
            {
                if (data[data.Length - i] != EndMarker[EndMarker.Length - i])
                    return TailKind.Unknown;
            }
            return TailKind.StaleOverwrite;
        }
    }
}
