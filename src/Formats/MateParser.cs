using System.Collections.Generic;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public enum MatePropertyKind
    {
        Tex2D,
        TexNull,
        TexRT,
        Color,
        Vector,
        Float,
        Range,
        TexOffset,
        TexScale,
        Cube,
    }

    public sealed class MateProperty
    {
        public MatePropertyKind Kind { get; internal set; }
        public string Name { get; internal set; }
        /// <summary>Tex2D または Cube のとき、ファイルに記録されたテクスチャ名をそのまま返す。</summary>
        public string TextureName { get; internal set; }
        /// <summary>Tex2D と TexOffset のとき</summary>
        public Vector2 Offset { get; internal set; }
        /// <summary>Tex2D と TexScale のとき</summary>
        public Vector2 Scale { get; internal set; }
        /// <summary>Color (r, g, b, a) と Vector のとき</summary>
        public Vector4 Value { get; internal set; }
        /// <summary>Float と Range のとき</summary>
        public float Float { get; internal set; }
    }

    public sealed class MateData
    {
        public string Name { get; internal set; }
        public string SourceFileName { get; internal set; }
        public string ShaderName { get; internal set; }
        public string DefMaterialName { get; internal set; }
        /// <summary>名前が gp03_ で始まり、描画順を持つときだけ</summary>
        public float? ManualRenderQueue { get; internal set; }
        public List<MateProperty> Properties { get; } = new List<MateProperty>();
        public List<KeyValuePair<string, bool>> Keywords { get; } = new List<KeyValuePair<string, bool>>();
    }

    /// <summary>ImportCM.LoadMaterial と ReadMaterial と同じ順で読む</summary>
    public static class MateParser
    {
        public static ParseResult<MateData> Parse(byte[] data) => BinReader.Run(data, ReadFile, TailClassifier.EndString);

        private static MateData ReadFile(BinReader r)
        {
            r.ExpectHeader("CM3D2_MATERIAL");
            r.ReadInt32();
            r.ReadString();
            return ReadBody(r);
        }

        /// <summary>.mate と .model が共有するマテリアル本体</summary>
        internal static MateData ReadBody(BinReader r)
        {
            var mate = new MateData
            {
                Name = r.ReadString(),
                ShaderName = r.ReadString(),
                DefMaterialName = r.ReadString(),
            };
            if (mate.Name.StartsWith("gp03_", System.StringComparison.Ordinal) && r.ReadBoolean())
                mate.ManualRenderQueue = r.ReadSingle();

            while (true)
            {
                var type = r.ReadString();
                if (type == "end")
                    return mate;
                var name = r.ReadString();
                switch (type)
                {
                    case "tex":
                        ReadTexture(r, mate, name);
                        break;
                    case "col":
                        mate.Properties.Add(new MateProperty { Kind = MatePropertyKind.Color, Name = name, Value = ReadVector4(r) });
                        break;
                    case "vec":
                        mate.Properties.Add(new MateProperty { Kind = MatePropertyKind.Vector, Name = name, Value = ReadVector4(r) });
                        break;
                    case "f":
                        mate.Properties.Add(new MateProperty { Kind = MatePropertyKind.Float, Name = name, Float = r.ReadSingle() });
                        break;
                    case "range":
                        mate.Properties.Add(new MateProperty { Kind = MatePropertyKind.Range, Name = name, Float = r.ReadSingle() });
                        break;
                    case "tex_offset":
                        mate.Properties.Add(new MateProperty { Kind = MatePropertyKind.TexOffset, Name = name, Offset = ReadVector2(r) });
                        break;
                    case "tex_scale":
                        mate.Properties.Add(new MateProperty { Kind = MatePropertyKind.TexScale, Name = name, Scale = ReadVector2(r) });
                        break;
                    case "keyword":
                        var count = r.ReadLoopCount(2);
                        for (var i = 0; i < count; i++)
                            mate.Keywords.Add(new KeyValuePair<string, bool>(r.ReadString(), r.ReadBoolean()));
                        break;
                    // ゲームは不明な型を警告だけで読み飛ばし、次の型名を読む
                }
            }
        }

        private static void ReadTexture(BinReader r, MateData mate, string name)
        {
            var type = r.ReadString();
            switch (type)
            {
                case "null":
                    mate.Properties.Add(new MateProperty { Kind = MatePropertyKind.TexNull, Name = name });
                    break;
                case "cube":
                case "tex2d":
                    var textureName = r.ReadString();
                    r.ReadString();
                    mate.Properties.Add(new MateProperty
                    {
                        Kind = type == "cube" ? MatePropertyKind.Cube : MatePropertyKind.Tex2D,
                        Name = name,
                        TextureName = textureName,
                        Offset = ReadVector2(r),
                        Scale = ReadVector2(r),
                    });
                    break;
                case "texRT":
                    r.ReadString();
                    r.ReadString();
                    mate.Properties.Add(new MateProperty { Kind = MatePropertyKind.TexRT, Name = name });
                    break;
            }
        }

        private static Vector2 ReadVector2(BinReader r) => new Vector2(r.ReadSingle(), r.ReadSingle());

        private static Vector4 ReadVector4(BinReader r) => new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }
}
