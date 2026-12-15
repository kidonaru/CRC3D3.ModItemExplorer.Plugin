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
            var data = PrefabCacheData.Parse(reader.ReadString());
            var owner = new ModelInstance(assetName, null);
            try
            {
                var meshes = new Mesh[ReadCount(reader)];
                for (int i = 0; i < meshes.Length; i++)
                    meshes[i] = ReadMesh(reader, owner);
                var textures = new Texture2D[ReadCount(reader)];
                for (int i = 0; i < textures.Length; i++)
                {
                    int width = reader.ReadInt32(), height = reader.ReadInt32();
                    var format = (TextureFormat)reader.ReadInt32();
                    var bytes = reader.ReadBytes(ReadCount(reader));
                    var texture = new Texture2D(width, height, format, false);
                    owner.Own(texture);
                    texture.LoadRawTextureData(bytes);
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

        private static int ReadCount(BinaryReader reader, int stride = 1)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / stride)
                throw new InvalidDataException("COM3D2 のキャッシュが壊れています。");
            return count;
        }

        private static Mesh ReadMesh(BinaryReader reader, ModelInstance owner)
        {
            Vector3[] ReadVectors()
            {
                var values = new Vector3[ReadCount(reader, 12)];
                for (int i = 0; i < values.Length; i++)
                    values[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                return values;
            }
            var mesh = new Mesh();
            owner.Own(mesh);
            var vertices = ReadVectors();
            if (vertices.Length > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            var normals = ReadVectors();
            mesh.normals = normals;
            var uv = new Vector2[ReadCount(reader, 8)];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            mesh.uv = uv;
            mesh.subMeshCount = ReadCount(reader);
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                var indices = new int[ReadCount(reader, 4)];
                for (int j = 0; j < indices.Length; j++) indices[j] = reader.ReadInt32();
                mesh.SetTriangles(indices, i);
            }
            if (normals.Length == 0) mesh.RecalculateNormals();
            return mesh;
        }
    }
}
