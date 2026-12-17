using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed class ComResources
    {
        private readonly string _dataDir;
        private readonly ComResourceFile _assets;
        private readonly Dictionary<string, long> _paths;

        public ComResources(string dataDir)
        {
            _dataDir = dataDir;
            _paths = new ComResourceFile(Path.Combine(dataDir, "globalgamemanagers")).ResourcePaths();
            _assets = new ComResourceFile(Path.Combine(dataDir, "resources.assets"));
        }

        public long Find(string path)
        {
            if (!_paths.TryGetValue(path, out var id) || _assets.TypeOf(id) != 1) return 0;
            using var stream = _assets.Open();
            return Hierarchy(stream, id).Any(part => part.mesh != 0) ? id : 0;
        }

        public ComResourcePrefab ReadPrefab(long gameObject)
        {
            using var stream = _assets.Open();
            var prefab = new ComResourcePrefab();
            var meshes = new Dictionary<long, int>();
            var materials = new Dictionary<long, int>();
            var textures = new Dictionary<long, int>();
            var shaders = new Dictionary<long, string>();

            BinaryReader Open(long id, int type) => _assets.Read(stream, id, type);

            int Texture(long id)
            {
                if (id == 0) return -1;
                if (textures.TryGetValue(id, out var index)) return index;
                using var reader = Open(id, 28);
                textures[id] = index = prefab.textures.Count;
                prefab.textures.Add(ComResourceTexture.Read(reader, _dataDir));
                return index;
            }

            int Surface(long id)
            {
                if (materials.TryGetValue(id, out var index)) return index;
                using var reader = Open(id, 21);
                var surface = ComResourceSurface.Read(reader);
                if (!shaders.TryGetValue(surface.shader, out var shader))
                {
                    using var source = Open(surface.shader, 48);
                    shaders[surface.shader] = shader = ComResourceSurface.ShaderName(source);
                }
                materials[id] = index = prefab.surfaces.Count;
                prefab.surfaces.Add(new ComResourcePrefab.Surface
                {
                    shader = shader, color = surface.color, texture = Texture(surface.texture),
                    scale = surface.scale, offset = surface.offset,
                });
                return index;
            }

            foreach (var (node, mesh, renderer) in Hierarchy(stream, gameObject))
            {
                prefab.nodes.Add(node);
                if (mesh == 0) continue;
                if (!meshes.TryGetValue(mesh, out node.mesh))
                {
                    using var reader = Open(mesh, 43);
                    meshes[mesh] = node.mesh = prefab.meshes.Count;
                    prefab.meshes.Add(ComResourceMesh.Read(reader));
                }
                // Unity 2022.3 の MeshRenderer で共有マテリアル配列が始まる位置。
                using var render = Open(renderer, 23);
                render.BaseStream.Position = 68;
                node.materials = new int[render.Count(12)];
                for (int i = 0; i < node.materials.Length; i++)
                    node.materials[i] = Surface(render.LocalId());
            }

            if (prefab.meshes.Count == 0) throw new InvalidDataException("配置できるメッシュがありません。");
            return prefab;
        }

        private IEnumerable<(ComResourcePrefab.Node node, long mesh, long renderer)> Hierarchy(Stream stream, long root)
        {
            BinaryReader Open(long id, int type) => _assets.Read(stream, id, type);
            var visited = new HashSet<long>();
            var pending = new Stack<(long id, int parent)>();
            pending.Push((root, -1));
            int index = 0;
            while (pending.Count != 0)
            {
                var (id, parent) = pending.Pop();
                if (!visited.Add(id)) throw new InvalidDataException("モデルの親子関係が不正です。");
                using var go = Open(id, 1);
                long transform = 0, filter = 0, renderer = 0;
                int count = go.Count(12);
                for (int i = 0; i < count; i++)
                {
                    long component = go.LocalId();
                    switch (_assets.TypeOf(component))
                    {
                        case 4: transform = component; break;
                        case 33: filter = component; break;
                        case 23: renderer = component; break;
                    }
                }
                go.ReadInt32();
                var name = go.AlignedString();
                go.ReadUInt16();
                if (!go.ReadBoolean() && parent >= 0) continue;
                using var t = Open(transform, 4);
                t.LocalId();
                var node = new ComResourcePrefab.Node
                {
                    name = name, parent = parent,
                    rotation = new Quaternion(t.ReadSingle(), t.ReadSingle(), t.ReadSingle(), t.ReadSingle()),
                    position = new Vector3(t.ReadSingle(), t.ReadSingle(), t.ReadSingle()),
                    scale = new Vector3(t.ReadSingle(), t.ReadSingle(), t.ReadSingle()),
                };
                long mesh = 0;
                if (filter != 0 && renderer != 0)
                {
                    using var render = Open(renderer, 23);
                    render.BaseStream.Position = 12;
                    using var source = Open(filter, 33);
                    source.BaseStream.Position = 12;
                    if (render.ReadBoolean()) mesh = source.LocalId();
                }
                yield return (node, mesh, renderer);
                int children = t.Count(12);
                var start = t.BaseStream.Position;
                for (int i = children - 1; i >= 0; i--)
                {
                    t.BaseStream.Position = start + i * 12L;
                    using var child = Open(t.LocalId(), 4);
                    pending.Push((child.LocalId(), index));
                }
                index++;
            }
        }
    }

    internal sealed class ComResourcePrefab
    {
        public readonly List<Node> nodes = new();
        public readonly List<Surface> surfaces = new();
        public readonly List<ComResourceMesh> meshes = new();
        public readonly List<ComResourceTexture> textures = new();

        internal sealed class Node
        {
            public string name;
            public int parent;
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 scale;
            public int mesh = -1;
            public int[] materials;
        }

        internal sealed class Surface
        {
            public string shader;
            public Color color;
            public int texture;
            public Vector2 offset;
            public Vector2 scale;
        }
    }
}
