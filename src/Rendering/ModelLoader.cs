using System;
using System.Collections.Generic;
using System.IO;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public sealed class LoadResult
    {
        /// <summary>失敗時は null</summary>
        public ModelInstance Instance { get; }
        /// <summary>成功時は null</summary>
        public string Error { get; }
        public bool Ok => Error == null;

        private LoadResult(ModelInstance instance, string error)
        {
            Instance = instance;
            Error = error;
        }

        internal static LoadResult Success(ModelInstance instance) => new LoadResult(instance, null);

        internal static LoadResult Failure(string error) => new LoadResult(null, error);
    }

    /// <summary>
    /// .menu か .model から ModelInstance を作る。メインスレッドだけで使う。
    /// 失敗したら作りかけのオブジェクトを全部片付けて、理由を返す
    /// </summary>
    public static class ModelLoader
    {
        /// <summary>最初の additem のモデルに、同じスロット宛てのマテリアル変更とテクスチャ変更を当てる</summary>
        public static LoadResult LoadFromMenu(string menuPath, ModFileIndex index, TextureStore textures)
        {
            if (!TryRead(menuPath, out var data, out var error))
                return LoadResult.Failure(error);
            var parsed = MenuParser.Parse(data);
            if (!parsed.Ok)
                return LoadResult.Failure($".menu を解析できません: {menuPath} ({parsed.Error})");
            var menu = parsed.Value;
            if (menu.AddItems.Count == 0)
                return LoadResult.Failure($".menu に additem がありません: {menuPath}");

            var addItem = menu.AddItems[0];
            var menuDirectory = Path.GetDirectoryName(menuPath);
            var modelPath = index.Resolve(WithExtension(addItem.ModelFile, ".model"), menuDirectory);
            if (modelPath == null)
                return LoadResult.Failure($"モデル {addItem.ModelFile} が Mod フォルダーにありません ({menuPath})");

            var changes = new MenuChanges { Directory = menuDirectory };
            foreach (var change in menu.MaterialChangesFor(addItem.SlotName))
            {
                var matePath = index.Resolve(WithExtension(change.MateFile, ".mate"), menuDirectory);
                var mate = matePath != null ? ReadMate(matePath) : null;
                if (matePath == null)
                    MTEUtils.LogWarning("{0}", $".mate {change.MateFile} が Mod フォルダーにありません ({menuPath})");
                if (mate != null)
                    changes.Materials[change.MaterialIndex] = (mate, Path.GetDirectoryName(matePath));
            }
            foreach (var change in menu.TextureChangesFor(addItem.SlotName))
            {
                if (!changes.Textures.TryGetValue(change.MaterialIndex, out var byProperty))
                    changes.Textures[change.MaterialIndex] = byProperty = new Dictionary<string, string>();
                byProperty[change.PropertyName] = WithExtension(change.TexFile, ".tex");
            }
            return Load(modelPath, changes, index, textures);
        }

        public static LoadResult LoadFromModel(string modelPath, ModFileIndex index, TextureStore textures)
        {
            return Load(modelPath, null, index, textures);
        }

        private sealed class MenuChanges
        {
            public string Directory;
            public readonly Dictionary<int, (MateData mate, string directory)> Materials = new Dictionary<int, (MateData, string)>();
            public readonly Dictionary<int, Dictionary<string, string>> Textures = new Dictionary<int, Dictionary<string, string>>();
        }

        private static LoadResult Load(string modelPath, MenuChanges changes, ModFileIndex index, TextureStore textures)
        {
            if (!TryRead(modelPath, out var data, out var error))
                return LoadResult.Failure(error);
            var parsed = ModelParser.Parse(data);
            if (!parsed.Ok)
                return LoadResult.Failure($".model を解析できません: {modelPath} ({parsed.Error})");
            var model = parsed.Value;

            var instance = new ModelInstance(model.Name, textures);
            try
            {
                Build(instance, model, Path.GetDirectoryName(modelPath), changes, index);
                return LoadResult.Success(instance);
            }
            catch (Exception e)
            {
                instance.Dispose();
                return LoadResult.Failure($"モデルを組み立てられません: {modelPath} ({e.Message})");
            }
        }

        private static void Build(ModelInstance instance, ModelData model, string modelDirectory, MenuChanges changes, ModFileIndex index)
        {
            var root = instance.Root.transform;
            var bones = new Transform[model.Bones.Length];
            var byName = new Dictionary<string, Transform>();
            var scaleBones = new Dictionary<string, Transform>();
            for (var i = 0; i < bones.Length; i++)
            {
                var bone = model.Bones[i];
                bones[i] = NewChild(bone.Name, root);
                byName[bone.Name] = bones[i];
                if (bone.HasScaleBone)
                    scaleBones[bone.Name] = NewChild(bone.Name + "_SCL_", bones[i]);
            }
            for (var i = 0; i < bones.Length; i++)
            {
                var bone = model.Bones[i];
                if (bone.ParentIndex >= 0)
                    bones[i].SetParent(bones[bone.ParentIndex], false);
                bones[i].localPosition = bone.LocalPosition;
                bones[i].localRotation = bone.LocalRotation;
                if (bone.LocalScale.HasValue)
                    bones[i].localScale = bone.LocalScale.Value;
            }

            var renderer = byName[model.RootBoneName].gameObject.AddComponent<SkinnedMeshRenderer>();
            instance.Renderer = renderer;
            renderer.updateWhenOffscreen = true;
            renderer.skinnedMotionVectors = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            if (!string.IsNullOrEmpty(model.ShadowCastingModeName)
                && Enum.TryParse<ShadowCastingMode>(model.ShadowCastingModeName, out var shadowCastingMode))
            {
                renderer.shadowCastingMode = shadowCastingMode;
            }

            var boneRefs = new Transform[model.BoneRefNames.Length];
            var missing = new List<string>();
            for (var i = 0; i < boneRefs.Length; i++)
            {
                var name = model.BoneRefNames[i];
                if (scaleBones.TryGetValue(name, out var scale))
                    boneRefs[i] = scale;
                else if (byName.TryGetValue(name, out var bone))
                    boneRefs[i] = bone;
                else
                    missing.Add(name);
            }
            if (missing.Count > 0)
                MTEUtils.LogWarning("{0}", $"モデル {model.Name} の参照ボーンがありません: {string.Join(", ", missing)}");

            instance.Mesh = new Mesh { name = TextureStore.NamePrefix + model.Name };
            FillMesh(instance.Mesh, model);
            renderer.bones = boneRefs;
            renderer.sharedMesh = instance.Mesh;

            for (var i = 0; i < model.Materials.Length; i++)
            {
                var mate = model.Materials[i];
                var mateDirectory = modelDirectory;
                Dictionary<string, string> textureOverrides = null;
                if (changes != null)
                {
                    if (changes.Materials.TryGetValue(i, out var replaced))
                        (mate, mateDirectory) = replaced;
                    changes.Textures.TryGetValue(i, out textureOverrides);
                }
                MaterialFactory.Create(mate, mateDirectory, textureOverrides, changes?.Directory, index, instance);
            }
            if (changes != null)
                WarnOutOfRange(model, changes);
            var materials = new Material[instance.Materials.Count];
            for (var i = 0; i < materials.Length; i++)
                materials[i] = instance.Materials[i];
            renderer.sharedMaterials = materials;
        }

        private static void FillMesh(Mesh mesh, ModelData model)
        {
            mesh.indexFormat = model.Vertices.Length > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = model.Vertices;
            mesh.normals = model.Normals;
            mesh.uv = model.Uv;
            if (model.Uv2 != null)
                mesh.uv2 = model.Uv2;
            if (model.Uv3 != null)
                mesh.uv3 = model.Uv3;
            if (model.Uv4 != null)
                mesh.uv4 = model.Uv4;
            mesh.bindposes = model.BindPoses;
            mesh.boneWeights = model.BoneWeights;
            mesh.subMeshCount = model.SubMeshTriangles.Length;
            for (var i = 0; i < model.SubMeshTriangles.Length; i++)
                mesh.SetTriangles(model.SubMeshTriangles[i], i);

            if (model.Tangents != null)
            {
                mesh.tangents = model.Tangents;
            }
            else
            {
                // ImportCM.LoadSkinMesh_R と同じく、Unity の計算した接線を COM3D2 の向きへ反転する
                mesh.RecalculateTangents();
                var tangents = new List<Vector4>();
                mesh.GetTangents(tangents);
                for (var i = 0; i < tangents.Count; i++)
                {
                    var t = tangents[i];
                    if (!Mathf.Approximately(t.w, -1f))
                        tangents[i] = new Vector4(-t.x, t.y, t.z, -t.w);
                }
                mesh.SetTangents(tangents);
            }
        }

        private static void WarnOutOfRange(ModelData model, MenuChanges changes)
        {
            foreach (var index in changes.Materials.Keys)
            {
                if (index < 0 || index >= model.Materials.Length)
                    MTEUtils.LogWarning("{0}", $"マテリアル変更の番号 {index} がモデル {model.Name} のマテリアル数 {model.Materials.Length} の範囲外です");
            }
            foreach (var index in changes.Textures.Keys)
            {
                if (index < 0 || index >= model.Materials.Length)
                    MTEUtils.LogWarning("{0}", $"テクスチャ変更の番号 {index} がモデル {model.Name} のマテリアル数 {model.Materials.Length} の範囲外です");
            }
        }

        private static Transform NewChild(string name, Transform parent)
        {
            var transform = new GameObject(name).transform;
            transform.SetParent(parent, false);
            return transform;
        }

        private static MateData ReadMate(string path)
        {
            if (!TryRead(path, out var data, out var error))
            {
                MTEUtils.LogWarning("{0}", error);
                return null;
            }
            var parsed = MateParser.Parse(data);
            if (parsed.Ok)
                return parsed.Value;
            MTEUtils.LogWarning("{0}", $".mate を解析できません: {path} ({parsed.Error})");
            return null;
        }

        private static bool TryRead(string path, out byte[] data, out string error)
        {
            try
            {
                data = File.ReadAllBytes(path);
                error = null;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                data = null;
                error = $"ファイルを読めません: {path} ({e.Message})";
                return false;
            }
        }

        private static string WithExtension(string fileName, string extension)
        {
            return fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ? fileName : fileName + extension;
        }
    }
}
