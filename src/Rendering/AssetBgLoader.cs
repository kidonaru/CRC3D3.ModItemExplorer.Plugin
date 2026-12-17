using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed class AssetBgLoader
    {
        private static readonly Dictionary<string, AssetBgLoader> Bundles = new(StringComparer.OrdinalIgnoreCase);
        private readonly AssetBundle _bundle;
        private readonly GameObject _prefab;
        private int _users;

        private AssetBgLoader(string path, byte[] bytes)
        {
            _bundle = AssetBundle.LoadFromMemory(bytes);
            if (_bundle == null)
                throw new InvalidDataException($"背景アセットを開けませんでした。{path}");
            try
            {
                var prefabs = _bundle.LoadAllAssets<GameObject>();
                if (prefabs.Length == 0)
                    throw new InvalidDataException($"背景アセットにプレハブがありません。{path}");
                _prefab = prefabs[0];
            }
            catch
            {
                _bundle.Unload(true);
                throw;
            }
        }

        public static ModelInstance Load(string assetName, string path, Func<byte[]> read = null)
        {
            if (path == null)
                throw new FileNotFoundException($"背景 Mod が見つかりません。{assetName}");
            if (!Bundles.TryGetValue(path, out var source))
                Bundles[path] = source = new AssetBgLoader(path, read == null ? File.ReadAllBytes(path) : read());

            var owner = new ModelInstance(assetName, null, () => source.Release(path));
            source._users++;
            try
            {
                var go = UnityEngine.Object.Instantiate(source._prefab, owner.Root.transform, false);
                var converted = new Dictionary<Material, Material>();
                foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var original = materials[i];
                        if (original == null) continue;
                        if (!converted.TryGetValue(original, out var material))
                        {
                            material = MaterialFactory.CreatePrefabMaterial(original.shader.name);
                            owner.AddMaterial(material);
                            if (original.HasProperty("_BaseColorLinear"))
                                material.SetColor("_Color", original.GetColor("_BaseColorLinear").gamma);
                            else if (original.HasProperty("_Color"))
                                material.SetColor("_Color", original.GetColor("_Color"));
                            // 旧形式ではシェーダーを復元できなくてもマテリアルに画像が残る。
                            if (original.HasProperty("_MainTex") || Array.IndexOf(original.GetTexturePropertyNames(), "_MainTex") >= 0)
                            {
                                material.SetTexture("_MainTex", original.GetTexture("_MainTex"));
                                material.SetTextureScale("_MainTex", original.GetTextureScale("_MainTex"));
                                material.SetTextureOffset("_MainTex", original.GetTextureOffset("_MainTex"));
                            }
                            converted.Add(original, material);
                        }
                        materials[i] = material;
                    }
                    renderer.sharedMaterials = materials;
                }
                return owner;
            }
            catch
            {
                owner.Dispose();
                throw;
            }
        }

        private void Release(string path)
        {
            if (--_users != 0) return;
            Bundles.Remove(path);
            _bundle.Unload(true);
        }
    }
}
