using System;
using System.Collections.Generic;
using System.IO;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>MateData から CRC で描けるマテリアルを作る。メインスレッドだけで使う</summary>
    internal static class MaterialFactory
    {
        private static readonly Dictionary<string, Shader> Shaders = new Dictionary<string, Shader>();
        private static readonly HashSet<string> WarnedShaders = new HashSet<string>();

        /// <param name="nearDirectory">MateData を読んだファイルのフォルダー</param>
        /// <param name="textureOverrides">プロパティ名から .tex のファイル名へ。.menu のテクスチャ変更</param>
        /// <param name="overrideDirectory">textureOverrides を書いた .menu のフォルダー</param>
        /// <param name="owner">作ったマテリアルと借りたテクスチャを持たせる先</param>
        public static void Create(
            Renderer renderer,
            MateData mate,
            string nearDirectory,
            IReadOnlyDictionary<string, string> textureOverrides,
            string overrideDirectory,
            ModFileIndex index,
            ModelInstance owner)
        {
            var material = ShaderServant.CreateMaterial(mate, renderer, owner.Materials.Count);
            MaterialRecipe recipe;
            if (material != null)
            {
                recipe = new MaterialRecipe
                {
                    Keywords = Array.Empty<KeyValuePair<string, bool>>(),
                    Blend = MaterialBlend.Keep,
                    RenderQueue = material.renderQueue,
                };
            }
            else
            {
                recipe = MaterialRules.For(mate.ShaderName, name => FindShader(name) != null);
                var shader = FindShader(recipe.ShaderName);
                if (shader == null)
                    throw new InvalidOperationException($"シェーダー {recipe.ShaderName} が CRC にありません");
                if (recipe.IsFallback && WarnedShaders.Add(mate.ShaderName ?? ""))
                    MTEUtils.LogWarning("{0}", $"シェーダー {mate.ShaderName} は CRC に無いため {recipe.ShaderName} で描きます (マテリアル {mate.Name})");
                material = new Material(shader);
            }
            material.name = ObjectNames.Model + mate.Name;
            owner.AddMaterial(material);
            foreach (var keyword in mate.Keywords)
                SetKeyword(material, keyword.Key, keyword.Value, false);
            var wrapMode = MaterialRules.WrapModeOf(mate.Name);
            foreach (var property in mate.Properties)
                ApplyProperty(material, recipe, property, nearDirectory, textureOverrides, index, owner, wrapMode);
            if (textureOverrides != null)
            {
                foreach (var pair in textureOverrides)
                    SetTexture(material, pair.Key, pair.Value, overrideDirectory, index, owner, wrapMode);
            }

            ApplyRecipe(material, recipe);
            if (recipe.RenderQueue.HasValue)
                material.renderQueue = RenderQueueOf(mate, recipe.RenderQueue.Value, nearDirectory, index);
        }

        internal static Material CreatePrefabMaterial(string shaderName)
        {
            var recipe = MaterialRules.ForPrefab(shaderName);
            var material = new Material(FindShader(recipe.ShaderName));
            ApplyRecipe(material, recipe);
            material.renderQueue = recipe.RenderQueue.Value;
            return material;
        }

        private static void ApplyRecipe(Material material, MaterialRecipe recipe)
        {
            foreach (var keyword in recipe.Keywords)
                SetKeyword(material, keyword.Key, keyword.Value, true);
            SetBlend(material, recipe.Blend);
        }

        private static void ApplyProperty(
            Material material,
            MaterialRecipe recipe,
            MateProperty property,
            string nearDirectory,
            IReadOnlyDictionary<string, string> textureOverrides,
            ModFileIndex index,
            ModelInstance owner,
            TextureWrapMode wrapMode)
        {
            var name = property.Name;
            switch (property.Kind)
            {
                case MatePropertyKind.Cube:
                case MatePropertyKind.Tex2D:
                    if (!IsTexture(material, name))
                        return;
                    if (textureOverrides == null || !textureOverrides.ContainsKey(name))
                        SetTexture(material, name, property.TextureName + ".tex", nearDirectory, index, owner, wrapMode);
                    if (property.Kind == MatePropertyKind.Tex2D)
                    {
                        material.SetTextureOffset(name, property.Offset);
                        material.SetTextureScale(name, property.Scale);
                    }
                    return;
                case MatePropertyKind.TexNull:
                    if (IsTexture(material, name))
                        material.SetTexture(name, null);
                    return;
                case MatePropertyKind.TexOffset:
                    if (IsTexture(material, name))
                        material.SetTextureOffset(name, property.Offset);
                    return;
                case MatePropertyKind.TexScale:
                    if (IsTexture(material, name))
                        material.SetTextureScale(name, property.Scale);
                    return;
                case MatePropertyKind.Color:
                case MatePropertyKind.Vector:
                    if (Is(material, name, ShaderPropertyType.Color))
                        material.SetColor(name, property.Value);
                    else if (Is(material, name, ShaderPropertyType.Vector))
                        material.SetVector(name, property.Value);
                    return;
                case MatePropertyKind.Float:
                case MatePropertyKind.Range:
                    var (target, value) = recipe.ConvertsLegacyFloats
                        ? MaterialRules.ConvertLegacyFloat(name, property.Float)
                        : (name, property.Float);
                    if (Is(material, target, ShaderPropertyType.Float) || Is(material, target, ShaderPropertyType.Range))
                        material.SetFloat(target, value);
                    return;
            }
        }

        private static void SetTexture(
            Material material,
            string property,
            string texName,
            string nearDirectory,
            ModFileIndex index,
            ModelInstance owner,
            TextureWrapMode wrapMode)
        {
            if (!IsTexture(material, property))
                return;
            var shader = material.shader;
            var dimension = shader.GetPropertyTextureDimension(shader.FindPropertyIndex(property));
            var source = owner.AcquireTexture(index, texName, nearDirectory, wrapMode);
            if (dimension == TextureDimension.Cube)
            {
                if (source != null && ShaderServant.IsAvailable)
                    material.SetTexture(property, owner.GetCubemap(source));
                return;
            }
            material.SetTexture(property, source);
        }

        /// <summary>ImportCM.ReadMaterial と同じく、gp03_ の指定か、マテリアル名と一致する .pmat があればそれを使う</summary>
        private static int RenderQueueOf(MateData mate, int fallback, string nearDirectory, ModFileIndex index)
        {
            if (mate.ManualRenderQueue.HasValue)
                return (int)mate.ManualRenderQueue.Value;
            var path = index.Resolve(mate.Name + ".pmat", nearDirectory);
            if (path == null)
                return fallback;
            byte[] data;
            try
            {
                data = File.ReadAllBytes(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                MTEUtils.LogWarning("{0}", $".pmat を読めませんでした: {path} ({e.Message})");
                return fallback;
            }
            var pmat = PmatParser.Parse(data);
            if (!pmat.Ok)
            {
                MTEUtils.LogWarning("{0}", $".pmat を解析できませんでした: {path} ({pmat.Error})");
                return fallback;
            }
            return pmat.Value.MaterialName == mate.Name ? (int)pmat.Value.RenderQueue : fallback;
        }

        /// <summary>MaterialConverterURP.SetKeyword と同じく、同名の float があれば 1 か 0 にする</summary>
        private static void SetKeyword(Material material, string keyword, bool enabled, bool setFloat)
        {
            if (enabled)
                material.EnableKeyword(keyword);
            else
                material.DisableKeyword(keyword);
            if (setFloat && material.HasProperty(keyword))
                material.SetFloat(keyword, enabled ? 1f : 0f);
        }

        /// <summary>MaterialConverterURP.SetMaterialBlendType の Opaque と Alpha</summary>
        private static void SetBlend(Material material, MaterialBlend blend)
        {
            if (blend == MaterialBlend.Keep)
                return;
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            var alpha = blend == MaterialBlend.Alpha;
            SetFloatIfAny(material, "_SrcBlend", (float)(alpha ? BlendMode.SrcAlpha : BlendMode.One));
            SetFloatIfAny(material, "_DstBlend", (float)(alpha ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            SetFloatIfAny(material, "_ZWrite", alpha ? 0f : 1f);
        }

        private static void SetFloatIfAny(Material material, string name, float value)
        {
            if (material.HasProperty(name))
                material.SetFloat(name, value);
        }

        private static bool IsTexture(Material material, string name) => Is(material, name, ShaderPropertyType.Texture);

        private static bool Is(Material material, string name, ShaderPropertyType type)
        {
            var shader = material.shader;
            var i = shader.FindPropertyIndex(name);
            return i >= 0 && shader.GetPropertyType(i) == type;
        }

        private static Shader FindShader(string name)
        {
            if (!Shaders.TryGetValue(name, out var shader))
            {
                shader = Shader.Find(name);
                Shaders[name] = shader;
            }
            return shader;
        }
    }
}
