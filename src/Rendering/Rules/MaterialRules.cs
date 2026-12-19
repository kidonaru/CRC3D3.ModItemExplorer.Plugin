using System;
using System.Collections.Generic;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public enum MaterialBlend
    {
        /// <summary>シェーダーの既定のまま</summary>
        Keep,
        Opaque,
        Alpha,
    }

    public sealed class MaterialRecipe
    {
        public string ShaderName { get; internal set; }
        /// <summary>有効にするか無効にするキーワード。同名の float プロパティも 1 か 0 にする</summary>
        public IReadOnlyList<KeyValuePair<string, bool>> Keywords { get; internal set; }
        public MaterialBlend Blend { get; internal set; }
        /// <summary>null ならシェーダーの既定。null でなければ .pmat と gp03_ の指定で上書きしてよい</summary>
        public int? RenderQueue { get; internal set; }
        /// <summary>CM3D2 のシェーダーの float を MyURP の意味へ直す (_HiPow、_ZTest2)</summary>
        public bool ConvertsLegacyFloats { get; internal set; }
        /// <summary>CRC に対応するシェーダーが無く、MyURP で代用した</summary>
        public bool IsFallback { get; internal set; }
    }

    /// <summary>CRC の MaterialConverterURP.ChangeURPMaterial と同じ判定を表で持つ</summary>
    public static class MaterialRules
    {
        public const string MyUrpShader = "MyURP/MyURPShader";
        public const string MyUrpOutlineShader = "MyURP/MyURPOutlineShader";
        public const string MyUrpMosaicShader = "MyURP/MyURPMosaicShader";

        private static readonly KeyValuePair<string, bool>[] NoKeywords = new KeyValuePair<string, bool>[0];

        /// <summary>元のシェーダー名に含まれる語と、有効にするキーワード</summary>
        private static readonly (string word, string keyword)[] KeywordRules =
        {
            ("Lightmap", "_USE_LIGHT_MAP_TEX"),
            ("Cutout", "_ALPHATEST_ON"),
            ("EzRiflect", "_USE_REFLECTION_MAP"),
            ("Toony", "_USE_TOON_RAMP_TEX"),
        };

        /// <param name="hasShader">CRC のビルドにその名前のシェーダーがあるか</param>
        public static MaterialRecipe For(string shaderName, Func<string, bool> hasShader)
        {
            shaderName = shaderName ?? "";
            if (shaderName.Contains("Mosaic"))
                return MyUrp(shaderName, MyUrpMosaicShader, null, false);
            if (shaderName.Contains("Outline"))
                return MyUrp(shaderName, MyUrpOutlineShader, QueueOf(shaderName), false);
            if (shaderName.Contains("CM3D2"))
                return MyUrp(shaderName, MyUrpShader, QueueOf(shaderName), false);
            if (shaderName.StartsWith("Unlit/", StringComparison.Ordinal) && hasShader(shaderName))
            {
                return new MaterialRecipe
                {
                    ShaderName = shaderName,
                    Keywords = NoKeywords,
                    Blend = MaterialBlend.Keep,
                    RenderQueue = shaderName.Contains("Transparent") ? 3000 : 2000,
                };
            }
            return MyUrp(shaderName, MyUrpShader, QueueOf(shaderName), true);
        }

        /// <summary>
        /// CM3D2 のシェーダーの float を MyURP のプロパティへ写す。
        /// _HiPow は 0.001〜50 を 0〜1 へ、_ZTest2 は 7 (Greater) なら _ZTest を Always、それ以外は LessEqual にする
        /// </summary>
        public static (string name, float value) ConvertLegacyFloat(string name, float value)
        {
            switch (name)
            {
                case "_HiPow":
                    return (name, Mathf.InverseLerp(0.001f, 50f, value));
                case "_ZTest2":
                    return ("_ZTest", Mathf.Approximately(value, 7f) ? 8f : 4f);
                default:
                    return (name, value);
            }
        }

        public static TextureWrapMode WrapModeOf(string materialName)
        {
            return (materialName ?? "").StartsWith("gp03_", StringComparison.OrdinalIgnoreCase)
                ? TextureWrapMode.Clamp
                : TextureWrapMode.Repeat;
        }

        public static MaterialRecipe ForPrefab(string shaderName)
        {
            return MyUrp(shaderName, MyUrpShader, QueueOf(shaderName), false, mainTextureOnly: true);
        }

        private static MaterialRecipe MyUrp(string original, string target, int? queue, bool isFallback, bool mainTextureOnly = false)
        {
            var keywords = new KeyValuePair<string, bool>[KeywordRules.Length];
            for (var i = 0; i < KeywordRules.Length; i++)
            {
                var (word, keyword) = KeywordRules[i];
                var enabled = (!mainTextureOnly || word == "Cutout") && original.Contains(word);
                keywords[i] = new KeyValuePair<string, bool>(keyword, enabled);
            }
            return new MaterialRecipe
            {
                ShaderName = target,
                Keywords = keywords,
                Blend = original.Contains("Trans") ? MaterialBlend.Alpha : MaterialBlend.Opaque,
                RenderQueue = queue,
                ConvertsLegacyFloats = true,
                IsFallback = isFallback,
            };
        }

        private static int QueueOf(string shaderName)
        {
            if (shaderName.Contains("Trans"))
                return 3000;
            if (shaderName.Contains("Cutout"))
                return 2450;
            return 2000;
        }
    }
}
