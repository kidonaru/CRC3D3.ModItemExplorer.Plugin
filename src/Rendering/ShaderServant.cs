using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>CRC3D3.ShaderServant が入っていれば、その公開メソッドをリフレクションで呼ぶ。メインスレッドだけで使う</summary>
    internal static class ShaderServant
    {
        private const string PluginGuid = "CRC3D3.ShaderServant";

        private static bool _resolved;
        private static Func<string, string, string, string, IEnumerable<KeyValuePair<string, float>>, Renderer, int, Material> _createMaterial;
        private static Func<Texture2D, Cubemap> _createCubemap;

        public static bool IsAvailable
        {
            get
            {
                Resolve();
                return _createMaterial != null;
            }
        }

        /// <summary>モデルが所有する新しいマテリアルを返す。対象外か未導入なら null</summary>
        public static Material CreateMaterial(MateData mate, Renderer renderer, int subMesh)
        {
            if (!IsAvailable)
                return null;
            var floats = mate.Properties
                .Where(p => p.Kind == MatePropertyKind.Float)
                .Select(p => new KeyValuePair<string, float>(p.Name, p.Float));
            return _createMaterial(mate.SourceFileName, mate.Name, mate.DefMaterialName, mate.ShaderName, floats, renderer, subMesh);
        }

        public static Cubemap CreateCubemap(Texture2D texture) => IsAvailable ? _createCubemap(texture) : null;

        private static void Resolve()
        {
            if (_resolved)
                return;
            _resolved = true;
            if (!Chainloader.PluginInfos.TryGetValue(PluginGuid, out var info) || info.Instance == null)
                return;
            _createMaterial = Bind<Func<string, string, string, string, IEnumerable<KeyValuePair<string, float>>, Renderer, int, Material>>(info.Instance, "CreateMaterial");
            _createCubemap = Bind<Func<Texture2D, Cubemap>>(info.Instance, "CreateCubemap");
            if (_createMaterial != null && _createCubemap != null)
                return;
            _createMaterial = null;
            _createCubemap = null;
            MTEUtils.LogWarning("{0}", $"{PluginGuid} {info.Metadata.Version} のメソッドが見つからないため、外部シェーダーを使いません");
        }

        private static T Bind<T>(object target, string method) where T : Delegate =>
            (T)Delegate.CreateDelegate(typeof(T), target, method, false, false);
    }
}
