using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;

namespace ModItemExplorer
{
    [BepInPlugin("COM3D2.ModItemExplorer.Cache", "ModItemExplorer Cache", "1.0.0")]
    public class CachePlugin : BaseUnityPlugin
    {
        private IEnumerator Start()
        {
            if (!Environment.GetCommandLineArgs().Contains("-mie-cache"))
                yield break;
            while (GameUty.BgFiles == null || GameMain.Instance == null || GameMain.Instance.BgMgr == null)
                yield return null;
            yield return Build();
            Application.Quit();
        }

        public static IEnumerator Build()
        {
            if (PhotoBGData.data == null) PhotoBGData.Create();
            if (PhotoBGObjectData.data == null) PhotoBGObjectData.Create();
            var folder = Path.Combine(Paths.BepInExRootPath, PrefabCacheData.DirectoryName);
            Directory.CreateDirectory(folder);
            Debug.Log("[MIE] キャッシュ作成開始 " + folder);
            var rows = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Save(string category, string label, string key, Func<GameObject> load)
            {
                if (key.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !seen.Add(key)) return;
                try
                {
                    var prefab = load();
                    var path = Path.Combine(folder, key + ".bin");
                    if (prefab == null || !WritePrefab(prefab, path + ".tmp"))
                    {
                        Debug.LogWarning("[MIE] 配置可能なメッシュがありません " + key);
                        return;
                    }
                    Publish(path);
                    rows.Add(key + "\t" + category + "\t" + label);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[MIE] 読み込み失敗 " + key + " " + e);
                }
            }

            foreach (var bg in PhotoBGData.data)
            {
                var name = bg.create_prefab_name;
                if (string.IsNullOrEmpty(name)) continue;
                Save("背景・" + bg.category, bg.name, "bg_" + name, () =>
                    GameMain.Instance.BgMgr.CreateAssetBundle(name)
                    ?? Resources.Load<GameObject>("BG/" + name)
                    ?? Resources.Load<GameObject>("BG/2_0/" + name));
                yield return null;
            }
            foreach (var prop in PhotoBGObjectData.data)
            {
                var resource = string.IsNullOrEmpty(prop.create_prefab_name) ? null : prop.create_prefab_name;
                var name = resource ?? prop.create_asset_bundle_name;
                if (string.IsNullOrEmpty(name)) continue;
                Save(prop.category, prop.name, "obj_" + name.Replace('/', '_'), () => resource == null
                    ? GameMain.Instance.BgMgr.CreateAssetBundle(name)
                    : Resources.Load<GameObject>("Prefab/" + resource + "_for25")
                        ?? Resources.Load<GameObject>("Prefab/" + resource));
                yield return null;
            }
            foreach (var item in MyRoomCustom.PlacementData.GetAllDatas(true))
            {
                if (string.IsNullOrEmpty(item.drawName)) continue;
                var category = MyRoomCustom.PlacementData.GetCategoryName(item.categoryID);
                if (category == "背景") continue;
                Save("マイルーム・" + category, item.drawName, "myroom_" + item.ID, item.GetPrefab);
                yield return null;
            }
            var index = Path.Combine(folder, "index.tsv");
            File.WriteAllLines(index + ".tmp", rows);
            Publish(index);
            Debug.Log("[MIE] キャッシュ作成完了 " + rows.Count + " 件");
        }

        private static void Publish(string path)
        {
            if (File.Exists(path))
                File.Replace(path + ".tmp", path, null);
            else
                File.Move(path + ".tmp", path);
        }

        private static bool WritePrefab(GameObject prefab, string path)
        {
            var data = new PrefabCacheData();
            var meshes = new List<Mesh>();
            var materials = new List<Material>();
            var textures = new List<Texture2D>();
            int Surface(Material m)
            {
                var index = materials.IndexOf(m);
                if (index >= 0) return index;
                materials.Add(m);
                bool main = m != null && m.HasProperty("_MainTex");
                var tex = main ? m.GetTexture("_MainTex") as Texture2D : null;
                if (tex != null && !textures.Contains(tex)) textures.Add(tex);
                data.surfaces.Add(new PrefabCacheData.Surface
                {
                    shader = m != null && m.shader != null ? m.shader.name : "",
                    color = m != null && m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white,
                    texture = textures.IndexOf(tex),
                    scale = main ? m.GetTextureScale("_MainTex") : Vector2.one,
                    offset = main ? m.GetTextureOffset("_MainTex") : Vector2.zero,
                });
                return materials.Count - 1;
            }

            void Visit(Transform t, int parent)
            {
                var node = new PrefabCacheData.Node
                {
                    name = t.name, parent = parent, position = t.localPosition,
                    rotation = t.localRotation, scale = t.localScale,
                };
                int index = data.nodes.Count;
                data.nodes.Add(node);
                var renderer = t.GetComponent<MeshRenderer>();
                var mesh = t.GetComponent<MeshFilter>()?.sharedMesh;
                if (renderer != null && renderer.enabled && mesh != null && mesh.isReadable && mesh.vertexCount > 0)
                {
                    if (!meshes.Contains(mesh)) meshes.Add(mesh);
                    node.mesh = meshes.IndexOf(mesh);
                    node.materials = renderer.sharedMaterials.Select(Surface).ToArray();
                }
                foreach (Transform child in t)
                    if (child.gameObject.activeSelf) Visit(child, index);
            }
            Visit(prefab.transform, -1);
            if (meshes.Count == 0) return false;

            using var writer = new BinaryWriter(File.Create(path));
            writer.Write(data.Serialize());
            writer.Write(meshes.Count);
            foreach (var mesh in meshes)
            {
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                var uv = mesh.uv;
                writer.Write(vertices.Length);
                foreach (var v in vertices) { writer.Write(v.x); writer.Write(v.y); writer.Write(v.z); }
                writer.Write(normals.Length);
                foreach (var n in normals) { writer.Write(n.x); writer.Write(n.y); writer.Write(n.z); }
                writer.Write(uv.Length);
                foreach (var p in uv) { writer.Write(p.x); writer.Write(p.y); }
                writer.Write(mesh.subMeshCount);
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    var indices = mesh.GetTriangles(i);
                    writer.Write(indices.Length);
                    foreach (int value in indices) writer.Write(value);
                }
            }
            writer.Write(textures.Count);
            foreach (var texture in textures) WriteTexture(writer, texture);
            return true;
        }

        private static void WriteTexture(BinaryWriter writer, Texture2D source)
        {
            var previous = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                copy.Apply();
                copy.Compress(false);
                var bytes = copy.GetRawTextureData();
                writer.Write(copy.width);
                writer.Write(copy.height);
                writer.Write((int)copy.format);
                writer.Write(bytes.Length);
                writer.Write(bytes);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(copy);
            }
        }
    }
}
