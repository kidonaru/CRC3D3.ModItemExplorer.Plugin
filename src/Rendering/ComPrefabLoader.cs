using System.IO;
using System.Linq;
using ModItemExplorer;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal static class ComPrefabLoader
    {
        public static ModelInstance Load(string assetName, string path)
        {
            if (path == null) throw new FileNotFoundException("COM3D2 のキャッシュが見つかりません。");
            using var reader = new BinaryReader(File.OpenRead(path));
            var prefab = new ComResourcePrefab(PrefabCacheData.Parse(reader.ReadString()));
            int meshCount = reader.Count(1);
            for (int i = 0; i < meshCount; i++) prefab.meshes.Add(ReadMesh(reader));
            int textureCount = reader.Count(16);
            for (int i = 0; i < textureCount; i++)
            {
                prefab.textures.Add(new ComResourceTexture
                {
                    width = reader.ReadInt32(), height = reader.ReadInt32(),
                    format = reader.ReadInt32(), mipCount = 1, bytes = reader.ReadBytes(reader.Count(1)),
                });
            }
            return Load(assetName, prefab);
        }

        public static ModelInstance Load(string assetName, ComResourcePrefab prefab)
        {
            var data = prefab.data;
            var owner = new ModelInstance(assetName, null);
            try
            {
                var meshes = new Mesh[prefab.meshes.Count];
                for (int i = 0; i < meshes.Length; i++)
                {
                    var source = prefab.meshes[i];
                    var mesh = meshes[i] = new Mesh();
                    owner.Own(mesh);
                    if (source.vertices.Length > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
                    mesh.vertices = source.vertices;
                    mesh.normals = source.normals;
                    mesh.uv = source.uv;
                    mesh.subMeshCount = source.triangles.Length;
                    for (int j = 0; j < mesh.subMeshCount; j++) mesh.SetTriangles(source.triangles[j], j);
                    if (source.normals.Length == 0) mesh.RecalculateNormals();
                }
                var textures = new Texture2D[prefab.textures.Count];
                for (int i = 0; i < textures.Length; i++)
                {
                    var source = prefab.textures[i];
                    var texture = new Texture2D(source.width, source.height, (TextureFormat)source.format, source.mipCount, false);
                    owner.Own(texture);
                    texture.LoadRawTextureData(source.bytes);
                    texture.Apply(false, true);
                    textures[i] = texture;
                }
                foreach (var surface in data.surfaces)
                {
                    var material = MaterialFactory.CreatePrefabMaterial(surface.shader);
                    owner.AddMaterial(material);
                    material.SetColor("_Color", surface.color);
                    if (surface.texture < 0) continue;
                    material.SetTexture("_MainTex", textures[surface.texture]);
                    material.SetTextureScale("_MainTex", surface.scale);
                    material.SetTextureOffset("_MainTex", surface.offset);
                }
                var nodes = new Transform[data.nodes.Count];
                for (int i = 0; i < nodes.Length; i++)
                {
                    var node = data.nodes[i];
                    var parent = node.parent < 0 ? owner.Root.transform : nodes[node.parent];
                    var go = new GameObject(node.name);
                    var t = nodes[i] = go.transform;
                    t.SetParent(parent, false);
                    t.localPosition = node.position;
                    t.localRotation = node.rotation;
                    t.localScale = node.scale;
                    if (node.mesh < 0) continue;
                    go.AddComponent<MeshFilter>().sharedMesh = meshes[node.mesh];
                    go.AddComponent<MeshRenderer>().sharedMaterials =
                        node.materials.Select(id => owner.Materials[id]).ToArray();
                }
                return owner;
            }
            catch
            {
                owner.Dispose();
                throw;
            }
        }

        private static ComResourceMesh ReadMesh(BinaryReader reader)
        {
            Vector3[] ReadVectors()
            {
                var values = new Vector3[reader.Count(12)];
                for (int i = 0; i < values.Length; i++)
                    values[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                return values;
            }
            var mesh = new ComResourceMesh { vertices = ReadVectors(), normals = ReadVectors() };
            var uv = new Vector2[reader.Count(8)];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            mesh.uv = uv;
            mesh.triangles = new int[reader.Count(4)][];
            for (int i = 0; i < mesh.triangles.Length; i++)
            {
                var indices = new int[reader.Count(4)];
                for (int j = 0; j < indices.Length; j++) indices[j] = reader.ReadInt32();
                mesh.triangles[i] = indices;
            }
            return mesh;
        }
    }
}
