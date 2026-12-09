namespace CRC3D3.ModItemExplorer.Plugin
{
    public sealed class PmatData
    {
        public int Hash { get; internal set; }
        /// <summary>ゲームはこの名前が対象のマテリアル名と一致するときだけ描画順を使う</summary>
        public string MaterialName { get; internal set; }
        public float RenderQueue { get; internal set; }
        /// <summary>書き出したツールが末尾に付けるシェーダー名。ゲームは読まない。無ければ null</summary>
        public string ShaderName { get; internal set; }
    }

    /// <summary>ImportCM.TryGetPriorityMaterial と同じ順で読む</summary>
    public static class PmatParser
    {
        public static ParseResult<PmatData> Parse(byte[] data) => BinReader.Run(data, Read, null);

        private static PmatData Read(BinReader r)
        {
            r.ExpectHeader("CM3D2_PMATERIAL");
            r.ReadInt32();
            var data = new PmatData { Hash = r.ReadInt32(), MaterialName = r.ReadString(), RenderQueue = r.ReadSingle() };
            if (r.Remaining > 0)
                data.ShaderName = r.ReadString();
            return data;
        }
    }
}
