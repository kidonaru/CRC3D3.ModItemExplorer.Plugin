using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public sealed class TexData
    {
        public int Version { get; internal set; }
        public TextureFormat Format { get; internal set; }
        public int Width { get; internal set; }
        public int Height { get; internal set; }
        /// <summary>無ければ null</summary>
        public Rect[] UvRects { get; internal set; }
        /// <summary>ARGB32 と RGB24 は PNG か JPEG のファイル、DXT1 と DXT5 は圧縮済みの画素</summary>
        public byte[] Data { get; internal set; }
    }

    /// <summary>ImportCM.LoadTextureFile と同じ順で読む</summary>
    public static class TexParser
    {
        public static ParseResult<TexData> Parse(byte[] data) => BinReader.Run(data, Read, null);

        private static TexData Read(BinReader r)
        {
            r.ExpectHeader("CM3D2_TEX");
            var tex = new TexData { Version = r.ReadInt32(), Format = TextureFormat.ARGB32 };
            r.ReadString();
            if (tex.Version >= 1010)
            {
                if (tex.Version >= 1011)
                {
                    var rectCount = r.ReadLoopCount(16);
                    if (rectCount > 0)
                    {
                        tex.UvRects = new Rect[rectCount];
                        for (var i = 0; i < rectCount; i++)
                            tex.UvRects[i] = new Rect(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    }
                }
                tex.Width = r.ReadInt32();
                tex.Height = r.ReadInt32();
                tex.Format = (TextureFormat)r.ReadInt32();
            }
            tex.Data = r.ReadBytes(r.ReadInt32());
            if (tex.Version == 1000)
            {
                if (tex.Data.Length < 24)
                    throw new ParseException($"版 1000 の画像が短く、PNG のヘッダーから大きさを読めません ({tex.Data.Length} バイト)");
                tex.Width = ReadBigEndianInt32(tex.Data, 16);
                tex.Height = ReadBigEndianInt32(tex.Data, 20);
            }
            switch (tex.Format)
            {
                case TextureFormat.ARGB32:
                case TextureFormat.RGB24:
                case TextureFormat.DXT1:
                case TextureFormat.DXT5:
                    return tex;
                default:
                    throw new ParseException($"対応していないテクスチャ形式です: {(int)tex.Format}");
            }
        }

        private static int ReadBigEndianInt32(byte[] b, int offset)
        {
            return (b[offset] << 24) | (b[offset + 1] << 16) | (b[offset + 2] << 8) | b[offset + 3];
        }
    }
}
