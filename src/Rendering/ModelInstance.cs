using System;
using System.Collections.Generic;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public sealed class ModelInstance : IDisposable
    {
        private readonly TextureStore _textures;
        private readonly List<Material> _materials = new List<Material>();
        private readonly List<TextureLease> _leases = new List<TextureLease>();

        /// <summary>名前は "MIE:モデル名"。ボーンと SkinnedMeshRenderer はこの子孫にある</summary>
        public GameObject Root { get; }
        public SkinnedMeshRenderer Renderer { get; internal set; }
        /// <summary>名前は "MIE:モデル名"</summary>
        public Mesh Mesh { get; internal set; }
        /// <summary>名前は "MIE:マテリアル名"。Renderer.sharedMaterials と同じ順</summary>
        public IReadOnlyList<Material> Materials => _materials;
        public bool IsDisposed { get; private set; }

        internal ModelInstance(string name, TextureStore textures)
        {
            _textures = textures;
            Root = new GameObject(ObjectNames.Model + name);
        }

        /// <summary>借りたテクスチャは Dispose で返す。見つからなければ null</summary>
        internal Texture2D AcquireTexture(ModFileIndex index, string texName, string nearDirectory)
        {
            var lease = _textures.Acquire(index, texName, nearDirectory);
            if (lease == null)
                return null;
            _leases.Add(lease);
            return lease.Texture;
        }

        internal void AddMaterial(Material material) => _materials.Add(material);

        /// <summary>借りているテクスチャを TextureStore の共有から外す。次に同じ .tex を読むモデルはファイルから読み直す</summary>
        public void DetachTextures()
        {
            foreach (var lease in _leases)
                _textures.Detach(lease);
        }

        /// <summary>GameObject、Mesh、Material を Destroy し、テクスチャを返す。2 度目以降は何もしない</summary>
        public void Dispose()
        {
            if (IsDisposed)
                return;
            IsDisposed = true;
            if (Root != null)
                UnityEngine.Object.Destroy(Root);
            if (Mesh != null)
                UnityEngine.Object.Destroy(Mesh);
            foreach (var material in _materials)
            {
                if (material != null)
                    UnityEngine.Object.Destroy(material);
            }
            _materials.Clear();
            foreach (var lease in _leases)
                _textures.Release(lease);
            _leases.Clear();
        }
    }
}
