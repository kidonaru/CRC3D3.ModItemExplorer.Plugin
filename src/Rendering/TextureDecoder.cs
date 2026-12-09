using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>TexData を Texture2D にする。失敗したら作りかけを消して null を返す</summary>
    internal static class TextureDecoder
    {
        public static Texture2D Decode(TexData tex, string name, out string error)
        {
            error = null;
            switch (tex.Format)
            {
                case TextureFormat.ARGB32:
                case TextureFormat.RGB24:
                {
                    var format = tex.Format == TextureFormat.RGB24 ? TextureFormat.RGB24 : TextureFormat.RGBA32;
                    var texture = new Texture2D(2, 2, format, mipChain: true) { name = name };
                    if (texture.LoadImage(tex.Data, markNonReadable: true))
                        return texture;
                    Object.Destroy(texture);
                    error = "画像を展開できません";
                    return null;
                }
                case TextureFormat.DXT1:
                case TextureFormat.DXT5:
                    return DecodeDxt(tex, name, out error);
                default:
                    error = $"対応していないテクスチャ形式です: {tex.Format}";
                    return null;
            }
        }

        /// <summary>TextureResource.CreateTexture2D と同じく、4 の倍数でない大きさは RenderTexture 経由で詰め直す</summary>
        private static Texture2D DecodeDxt(TexData tex, string name, out string error)
        {
            error = null;
            var paddedWidth = (tex.Width + 3) & -4;
            var paddedHeight = (tex.Height + 3) & -4;
            var padded = new Texture2D(paddedWidth, paddedHeight, tex.Format, mipChain: false) { name = name };
            if (tex.Data.Length < padded.GetRawTextureData().Length)
            {
                Object.Destroy(padded);
                error = "圧縮された画素の長さが大きさに足りません";
                return null;
            }
            padded.LoadRawTextureData(tex.Data);
            padded.Apply(false, true);
            if (paddedWidth == tex.Width && paddedHeight == tex.Height)
                return padded;

            var active = RenderTexture.active;
            var temporary = RenderTexture.GetTemporary(tex.Width, tex.Height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(padded, temporary);
            var texture = new Texture2D(tex.Width, tex.Height, TextureFormat.RGBA32, mipChain: false) { name = name };
            RenderTexture.active = temporary;
            texture.ReadPixels(new Rect(0, 0, tex.Width, tex.Height), 0, 0);
            texture.Apply(false, true);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(temporary);
            Object.Destroy(padded);
            return texture;
        }
    }
}
