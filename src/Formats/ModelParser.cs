using System.Collections.Generic;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public sealed class ModelBone
    {
        public string Name { get; internal set; }
        /// <summary>名前に _SCL_ を付けた子ボーンを持つ。ボーン参照はそちらを優先する</summary>
        public bool HasScaleBone { get; internal set; }
        /// <summary>負ならモデルのルートの子</summary>
        public int ParentIndex { get; internal set; }
        public Vector3 LocalPosition { get; internal set; }
        public Quaternion LocalRotation { get; internal set; }
        public Vector3? LocalScale { get; internal set; }
    }

    public sealed class ModelData
    {
        public int Version { get; internal set; }
        public string Name { get; internal set; }
        public string RootBoneName { get; internal set; }
        /// <summary>UnityEngine.Rendering.ShadowCastingMode の名前。版 2104 以上だけ</summary>
        public string ShadowCastingModeName { get; internal set; }
        public ModelBone[] Bones { get; internal set; }
        /// <summary>Bones に無い名前を含むことがある</summary>
        public string[] BoneRefNames { get; internal set; }
        public Matrix4x4[] BindPoses { get; internal set; }
        public Vector3[] Vertices { get; internal set; }
        public Vector3[] Normals { get; internal set; }
        public Vector2[] Uv { get; internal set; }
        public Vector2[] Uv2 { get; internal set; }
        public Vector2[] Uv3 { get; internal set; }
        public Vector2[] Uv4 { get; internal set; }
        /// <summary>頂点数と一致しなければ null</summary>
        public Vector4[] Tangents { get; internal set; }
        public BoneWeight[] BoneWeights { get; internal set; }
        public int[][] SubMeshTriangles { get; internal set; }
        public MateData[] Materials { get; internal set; }
        public int MorphCount { get; internal set; }
        public bool HasSkinThickness { get; internal set; }
    }

    /// <summary>
    /// ImportCM.LoadSkinMesh_R と同じ順で読む。
    /// ゲームの読み込みが例外で止まる添字の範囲外とルートボーンの欠落は、解析の失敗にする。
    /// </summary>
    public static class ModelParser
    {
        public static ParseResult<ModelData> Parse(byte[] data) => BinReader.Run(data, Read, TailClassifier.EndString);

        private static ModelData Read(BinReader r)
        {
            r.ExpectHeader("CM3D2_MESH");
            var model = new ModelData { Version = r.ReadInt32(), Name = r.ReadString(), RootBoneName = r.ReadString() };
            var version = model.Version;
            var boneCount = r.ReadCount(34);
            if (2104 <= version && version < 2200)
                model.ShadowCastingModeName = r.ReadString();

            var bones = new ModelBone[boneCount];
            var boneNames = new HashSet<string>();
            for (var i = 0; i < boneCount; i++)
            {
                bones[i] = new ModelBone { Name = r.ReadString(), HasScaleBone = r.ReadByte() != 0 };
                boneNames.Add(bones[i].Name);
            }
            if (!boneNames.Contains(model.RootBoneName))
                throw new ParseException($"ルートボーン {model.RootBoneName} がボーンにありません");
            for (var i = 0; i < boneCount; i++)
            {
                var parent = r.ReadInt32();
                if (parent >= boneCount)
                    throw new ParseException($"ボーン {bones[i].Name} の親の番号 {parent} がボーン数 {boneCount} 以上です");
                bones[i].ParentIndex = parent;
            }
            foreach (var bone in bones)
            {
                bone.LocalPosition = ReadVector3(r);
                bone.LocalRotation = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                if (2001 <= version && r.ReadBoolean())
                    bone.LocalScale = ReadVector3(r);
            }
            model.Bones = bones;

            var vertexCount = r.ReadCount(32);
            var subMeshCount = r.ReadCount(4);
            var boneRefCount = r.ReadCount(65);
            model.BoneRefNames = new string[boneRefCount];
            for (var i = 0; i < boneRefCount; i++)
                model.BoneRefNames[i] = r.ReadString();
            r.RequireCount(boneRefCount, 64);
            model.BindPoses = new Matrix4x4[boneRefCount];
            for (var i = 0; i < boneRefCount; i++)
            {
                var m = new Matrix4x4();
                for (var j = 0; j < 16; j++)
                    m[j] = r.ReadSingle();
                model.BindPoses[i] = m;
            }

            ReadVertices(r, model, vertexCount);

            var tangentCount = r.ReadInt32();
            if (tangentCount > 0)
            {
                r.RequireCount(tangentCount, 16);
                var tangents = new Vector4[tangentCount];
                for (var i = 0; i < tangentCount; i++)
                    tangents[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                if (tangentCount == vertexCount)
                    model.Tangents = tangents;
            }

            r.RequireCount(vertexCount, 24);
            model.BoneWeights = new BoneWeight[vertexCount];
            for (var i = 0; i < vertexCount; i++)
            {
                var w = new BoneWeight
                {
                    boneIndex0 = ReadBoneIndex(r, boneRefCount),
                    boneIndex1 = ReadBoneIndex(r, boneRefCount),
                    boneIndex2 = ReadBoneIndex(r, boneRefCount),
                    boneIndex3 = ReadBoneIndex(r, boneRefCount),
                    weight0 = r.ReadSingle(),
                    weight1 = r.ReadSingle(),
                    weight2 = r.ReadSingle(),
                    weight3 = r.ReadSingle(),
                };
                model.BoneWeights[i] = w;
            }

            model.SubMeshTriangles = new int[subMeshCount][];
            for (var i = 0; i < subMeshCount; i++)
                model.SubMeshTriangles[i] = ReadTriangles(r, vertexCount);

            var materialCount = r.ReadCount(4);
            model.Materials = new MateData[materialCount];
            for (var i = 0; i < materialCount; i++)
                model.Materials[i] = MateParser.ReadBody(r);

            while (true)
            {
                var block = r.ReadString();
                if (block == "end")
                    break;
                // ゲームは morph 以外のブロック名を読み飛ばし、次のブロック名を読む
                if (block == "morph")
                {
                    SkipMorph(r, version);
                    model.MorphCount++;
                }
            }

            if (2100 <= version && r.ReadInt32() != 0)
            {
                SkipSkinThickness(r);
                model.HasSkinThickness = true;
            }
            return model;
        }

        private static void ReadVertices(BinReader r, ModelData model, int vertexCount)
        {
            var hasUv2 = false;
            var hasUv3 = false;
            var hasUv4 = false;
            var extraUvCount = 0;
            if (2101 <= model.Version)
            {
                hasUv2 = r.ReadBoolean();
                hasUv3 = r.ReadBoolean();
                hasUv4 = r.ReadBoolean();
                // uv5 から uv8 はゲームも読んで捨てる
                for (var i = 0; i < 4; i++)
                {
                    if (r.ReadBoolean())
                        extraUvCount++;
                }
            }
            var stride = 32 + 8 * ((hasUv2 ? 1 : 0) + (hasUv3 ? 1 : 0) + (hasUv4 ? 1 : 0) + extraUvCount);
            r.RequireCount(vertexCount, stride);

            model.Vertices = new Vector3[vertexCount];
            model.Normals = new Vector3[vertexCount];
            model.Uv = new Vector2[vertexCount];
            model.Uv2 = hasUv2 ? new Vector2[vertexCount] : null;
            model.Uv3 = hasUv3 ? new Vector2[vertexCount] : null;
            model.Uv4 = hasUv4 ? new Vector2[vertexCount] : null;
            for (var i = 0; i < vertexCount; i++)
            {
                model.Vertices[i] = ReadVector3(r);
                model.Normals[i] = ReadVector3(r);
                model.Uv[i] = ReadVector2(r);
                if (hasUv2)
                    model.Uv2[i] = ReadVector2(r);
                if (hasUv3)
                    model.Uv3[i] = ReadVector2(r);
                if (hasUv4)
                    model.Uv4[i] = ReadVector2(r);
                r.Skip(8 * extraUvCount);
            }
        }

        private static int ReadBoneIndex(BinReader r, int boneRefCount)
        {
            int index = r.ReadUInt16();
            if (index >= boneRefCount)
                throw new ParseException($"ボーンウェイトの番号 {index} が参照ボーン数 {boneRefCount} 以上です");
            return index;
        }

        private static int[] ReadTriangles(BinReader r, int vertexCount)
        {
            var count = r.ReadCount(2);
            if (count % 3 != 0)
                throw new ParseException($"三角形の頂点番号の数 {count} が 3 の倍数ではありません");
            var triangles = new int[count];
            for (var i = 0; i < count; i++)
            {
                int index = r.ReadUInt16();
                if (index >= vertexCount)
                    throw new ParseException($"三角形の頂点番号 {index} が頂点数 {vertexCount} 以上です");
                triangles[i] = index;
            }
            return triangles;
        }

        /// <summary>TMorph.LoadMoprhData2 と同じ量を読み飛ばす</summary>
        private static void SkipMorph(BinReader r, int version)
        {
            r.ReadString();
            var count = r.ReadCount(26);
            var hasTangents = 2102 <= version && r.ReadBoolean();
            var stride = 2 + 24 + (hasTangents ? 16 : 0);
            r.RequireCount(count, stride);
            r.Skip(count * stride);
        }

        /// <summary>SkinThickness.Deserialize と同じ量を読み飛ばす</summary>
        private static void SkipSkinThickness(BinReader r)
        {
            if (r.ReadString() != "SkinThickness")
                throw new ParseException("SkinThickness のヘッダーが不正です");
            r.ReadInt32();
            r.ReadBoolean();
            var groupCount = r.ReadLoopCount(1);
            for (var g = 0; g < groupCount; g++)
            {
                r.ReadString();
                r.ReadString();
                r.ReadString();
                r.ReadString();
                r.ReadInt32();
                var pointCount = r.ReadLoopCount(1);
                for (var p = 0; p < pointCount; p++)
                {
                    r.ReadString();
                    r.ReadSingle();
                    var defCount = r.ReadLoopCount(12);
                    r.Skip(defCount * 12);
                }
            }
        }

        private static Vector2 ReadVector2(BinReader r) => new Vector2(r.ReadSingle(), r.ReadSingle());

        private static Vector3 ReadVector3(BinReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }
}
