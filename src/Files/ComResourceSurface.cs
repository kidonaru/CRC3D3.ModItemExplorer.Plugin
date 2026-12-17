using System.IO;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed class ComResourceSurface
    {
        public Color color = Color.white;
        public Vector2 scale = Vector2.one, offset;
        public long texture, shader;

        public static ComResourceSurface Read(BinaryReader reader)
        {
            reader.AlignedString();
            var surface = new ComResourceSurface { shader = reader.LocalId() };
            SkipStrings(reader); // 有効なキーワード
            SkipStrings(reader); // 無効なキーワード
            reader.BaseStream.Position += 12; // GI、インスタンシング、描画順
            SkipStrings(reader, 2); // タグと値
            SkipStrings(reader); // 無効なパス

            for (var n = reader.Count(32); n > 0; n--)
            {
                var property = reader.AlignedString();
                var texture = reader.LocalId();
                var scale = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                var offset = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                if (property != "_MainTex") continue;
                surface.texture = texture;
                surface.scale = scale;
                surface.offset = offset;
            }
            // 整数と浮動小数点のプロパティはどちらも名前と4バイトの値。
            for (var i = 0; i < 2; i++)
                for (var n = reader.Count(8); n > 0; n--)
                {
                    reader.AlignedString();
                    reader.ReadInt32();
                }
            for (var n = reader.Count(20); n > 0; n--)
            {
                var property = reader.AlignedString();
                var color = new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                if (property == "_Color") surface.color = color;
            }
            return surface;
        }

        private static void SkipStrings(BinaryReader reader, int columns = 1)
        {
            for (var n = reader.Count(columns * 4) * columns; n > 0; n--)
                reader.AlignedString();
        }

        public static string ShaderName(BinaryReader reader)
        {
            var name = reader.AlignedString();
            if (name.Length != 0) return name;

            // Unity 2022.3 の Windows 版では可変長のパス群の後に名前、エディター、フォールバック、D3D11 用の表が続く。
            var stream = reader.BaseStream;
            for (var start = stream.Position; start + 36 <= stream.Length; start += 4)
            {
                stream.Position = start;
                if (!SkipString(true) || !SkipString(false) || !SkipString(false)) continue;
                // 依存関係とパイプライン別エディターは空、フラグに続く対象プラットフォームは D3D11 (4) のみ。
                if (reader.ReadInt32() != 0 || reader.ReadInt32() != 0 || reader.ReadUInt32() > 1 ||
                    reader.ReadInt32() != 1 || reader.ReadInt32() != 4 || reader.ReadInt32() != 1)
                    continue;
                stream.Position = start;
                return reader.AlignedString();
            }
            throw new InvalidDataException("シェーダー名を読み取れませんでした。");

            bool SkipString(bool required)
            {
                var length = reader.ReadInt32();
                if (length < (required ? 1 : 0) || length > 256 || length > stream.Length - stream.Position)
                    return false;
                for (var i = 0; i < length; i++)
                    if (reader.ReadByte() < 32) return false;
                reader.Align4();
                return stream.Position + 24 <= stream.Length;
            }
        }
    }

    internal sealed class ComResourceTexture
    {
        public int width, height, format, mipCount;
        public byte[] bytes;

        public static ComResourceTexture Read(BinaryReader reader, string dataDir)
        {
            var name = reader.AlignedString();
            reader.BaseStream.Position += 8; // フォールバック形式とフラグ
            var texture = new ComResourceTexture { width = reader.ReadInt32(), height = reader.ReadInt32() };
            var size = reader.ReadInt32();
            reader.ReadInt32(); // 省略されたミップ数
            texture.format = reader.ReadInt32();
            texture.mipCount = reader.ReadInt32();
            reader.BaseStream.Position += 56; // 読み込みフラグ、サンプリング設定、色空間
            var platformData = reader.Count(1);
            reader.BaseStream.Position += platformData;
            reader.Align4();
            var inlineSize = reader.Count(1);
            if (texture.width <= 0 || texture.height <= 0 || texture.mipCount <= 0 ||
                size <= 0 || size > 256 * 1024 * 1024)
                throw new InvalidDataException($"テクスチャのサイズが不正です。{name}");
            if (inlineSize != 0)
            {
                if (inlineSize != size) throw new InvalidDataException($"画像データの長さが不正です。{name}");
                texture.bytes = reader.ReadBytes(size);
                return texture;
            }

            var offset = reader.ReadInt64();
            var length = reader.ReadInt32();
            var file = reader.AlignedString();
            if (file != "resources.assets.resS" || offset < 0 || length != size)
                throw new InvalidDataException($"テクスチャの参照が不正です。{name}");
            using var source = new BinaryReader(File.OpenRead(Path.Combine(dataDir, file)));
            if (offset > source.BaseStream.Length - size)
                throw new InvalidDataException($"テクスチャがファイルの範囲外です。{name}");
            source.BaseStream.Position = offset;
            texture.bytes = source.ReadBytes(size);
            if (texture.bytes.Length != size) throw new EndOfStreamException($"画像データが途中で切れています。{name}");
            return texture;
        }
    }
}
