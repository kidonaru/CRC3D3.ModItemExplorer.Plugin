using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class ModelParserTests
    {
        /// <summary>ImportCM.LoadSkinMesh_R が読む順に書く。既定は 2 ボーン、3 頂点、1 三角形、1 マテリアル</summary>
        private sealed class ModelSpec
        {
            public int Version = 1000;
            public string RootBone = "Bip01";
            public string ShadowMode = "Off";
            public (string name, bool scl, int parent, Vector3? scale)[] Bones =
            {
                ("Bip01", false, -1, null),
                ("Bip01 Spine", true, 0, new Vector3(1f, 2f, 3f)),
            };
            public string[] BoneRefs = { "Bip01", "Bip01 Spine" };
            public int VertexCount = 3;
            public bool[] UvFlags = new bool[7];
            public int TangentCount = 3;
            public int WeightBoneIndex = 1;
            public int[][] SubMeshes = { new[] { 0, 1, 2 } };
            public int MaterialCount = 1;
            public List<string> Blocks = new List<string>();
            public (int count, bool tangents)[] Morphs = new (int, bool)[0];
            public bool SkinThickness;

            public byte[] Build() => Bytes.Build(w =>
            {
                w.Write("CM3D2_MESH");
                w.Write(Version);
                w.Write("model1");
                w.Write(RootBone);
                w.Write(Bones.Length);
                if (2104 <= Version && Version < 2200)
                    w.Write(ShadowMode);
                foreach (var b in Bones) { w.Write(b.name); w.Write((byte)(b.scl ? 1 : 0)); }
                foreach (var b in Bones) w.Write(b.parent);
                for (var i = 0; i < Bones.Length; i++)
                {
                    w.WriteFloats(i, 0f, 0f, 0f, 0f, 0f, 1f);
                    if (Version >= 2001)
                    {
                        w.Write(Bones[i].scale.HasValue);
                        if (Bones[i].scale is Vector3 s) w.WriteFloats(s.x, s.y, s.z);
                    }
                }
                w.Write(VertexCount);
                w.Write(SubMeshes.Length);
                w.Write(BoneRefs.Length);
                foreach (var name in BoneRefs) w.Write(name);
                for (var i = 0; i < BoneRefs.Length; i++)
                    for (var j = 0; j < 16; j++) w.Write((float)(i * 16 + j));
                if (Version >= 2101)
                    foreach (var f in UvFlags) w.Write(f);
                for (var v = 0; v < VertexCount; v++)
                {
                    w.WriteFloats(v, 0f, 0f, 0f, 1f, 0f, 0.5f, v);
                    for (var u = 0; u < 7; u++)
                        if (Version >= 2101 && UvFlags[u]) w.WriteFloats(u + 2, v);
                }
                w.Write(TangentCount);
                for (var t = 0; t < TangentCount; t++) w.WriteFloats(1f, 0f, 0f, -1f);
                for (var v = 0; v < VertexCount; v++)
                {
                    w.Write((ushort)0); w.Write((ushort)WeightBoneIndex); w.Write((ushort)0); w.Write((ushort)0);
                    w.WriteFloats(0.75f, 0.25f, 0f, 0f);
                }
                foreach (var sub in SubMeshes)
                {
                    w.Write(sub.Length);
                    foreach (var i in sub) w.Write((ushort)i);
                }
                w.Write(MaterialCount);
                for (var m = 0; m < MaterialCount; m++)
                    MateParserTests.WriteBody(w, "mat" + m, "CM3D2/Toony_Lighted_Outline", b => { b.Write("f"); b.Write("_OutlineWidth"); b.Write(0.002f); });
                foreach (var block in Blocks) w.Write(block);
                foreach (var (count, tangents) in Morphs)
                {
                    w.Write("morph");
                    w.Write("smile");
                    w.Write(count);
                    if (Version >= 2102) w.Write(tangents);
                    for (var i = 0; i < count; i++)
                    {
                        w.Write((ushort)i);
                        w.WriteFloats(0f, 0f, 0f, 0f, 0f, 0f);
                        if (Version >= 2102 && tangents) w.WriteFloats(0f, 0f, 0f, 0f);
                    }
                }
                w.Write("end");
                if (Version >= 2100)
                {
                    w.Write(SkinThickness ? 1 : 0);
                    if (SkinThickness)
                    {
                        w.Write("SkinThickness");
                        w.Write(100);
                        w.Write(true);
                        w.Write(1);
                        w.Write("hip"); w.Write("hip"); w.Write("Bip01"); w.Write("Bip01 Spine"); w.Write(20);
                        w.Write(2);
                        for (var p = 0; p < 2; p++)
                        {
                            w.Write("Bip01"); w.Write(0.5f);
                            w.Write(3);
                            for (var d = 0; d < 3; d++) { w.Write(d * 20); w.Write(d); w.Write(0.1f); }
                        }
                    }
                }
            });
        }

        private static ModelData ParseOk(ModelSpec spec)
        {
            var result = ModelParser.Parse(spec.Build());
            Assert.True(result.Ok, result.Error);
            Assert.Equal(TailKind.None, result.Tail);
            Assert.Equal(0, result.TailBytes);
            return result.Value;
        }

        [Fact]
        public void Version1000_ReadsMeshWithoutScaleUvFlagsOrSkinThickness()
        {
            var model = ParseOk(new ModelSpec { Version = 1000 });

            Assert.Equal(1000, model.Version);
            Assert.Equal("model1", model.Name);
            Assert.Equal("Bip01", model.RootBoneName);
            Assert.Null(model.ShadowCastingModeName);
            Assert.Equal(new[] { "Bip01", "Bip01 Spine" }, model.Bones.Select(b => b.Name));
            Assert.Equal(new[] { false, true }, model.Bones.Select(b => b.HasScaleBone));
            Assert.Equal(new[] { -1, 0 }, model.Bones.Select(b => b.ParentIndex));
            Assert.Equal(new Vector3(1f, 0f, 0f), model.Bones[1].LocalPosition);
            Assert.Equal(new Quaternion(0f, 0f, 0f, 1f), model.Bones[1].LocalRotation);
            Assert.All(model.Bones, b => Assert.Null(b.LocalScale));
            Assert.Equal(new[] { "Bip01", "Bip01 Spine" }, model.BoneRefNames);
            Assert.Equal(2, model.BindPoses.Length);
            Assert.Equal(16f, model.BindPoses[1].m00);
            Assert.Equal(17f, model.BindPoses[1].m10);
            Assert.Equal(20f, model.BindPoses[1].m01);
            Assert.Equal(new Vector3(2f, 0f, 0f), model.Vertices[2]);
            Assert.Equal(new Vector3(0f, 1f, 0f), model.Normals[2]);
            Assert.Equal(new Vector2(0.5f, 2f), model.Uv[2]);
            Assert.Null(model.Uv2);
            Assert.Null(model.Uv3);
            Assert.Null(model.Uv4);
            Assert.Equal(3, model.Tangents.Length);
            Assert.Equal(1, model.BoneWeights[0].boneIndex1);
            Assert.Equal(0.75f, model.BoneWeights[0].weight0);
            Assert.Equal(new[] { 0, 1, 2 }, model.SubMeshTriangles.Single());
            Assert.Equal("CM3D2/Toony_Lighted_Outline", model.Materials.Single().ShaderName);
            Assert.Equal(0, model.MorphCount);
            Assert.False(model.HasSkinThickness);
        }

        [Fact]
        public void Version2001_ReadsBoneScaleWhenFlagged()
        {
            var model = ParseOk(new ModelSpec { Version = 2001 });

            Assert.Null(model.Bones[0].LocalScale);
            Assert.Equal(new Vector3(1f, 2f, 3f), model.Bones[1].LocalScale);
        }

        [Fact]
        public void Version2101_ReadsFlaggedUvsAndSkipsUv5To8()
        {
            var model = ParseOk(new ModelSpec { Version = 2101, UvFlags = new[] { true, false, true, true, false, false, true } });

            Assert.Equal(new Vector2(2f, 1f), model.Uv2[1]);
            Assert.Null(model.Uv3);
            Assert.Equal(new Vector2(4f, 1f), model.Uv4[1]);
            Assert.Equal(new Vector2(0.5f, 1f), model.Uv[1]);
        }

        [Theory]
        [InlineData(2103, null)]
        [InlineData(2104, "TwoSided")]
        [InlineData(2200, null)]
        public void ShadowCastingMode_ExistsOnlyFrom2104Below2200(int version, string expected)
        {
            var model = ParseOk(new ModelSpec { Version = version, ShadowMode = "TwoSided" });

            Assert.Equal(expected, model.ShadowCastingModeName);
        }

        [Fact]
        public void MorphsWithAndWithoutTangents_AreCounted()
        {
            var model = ParseOk(new ModelSpec { Version = 2102, Morphs = new[] { (3, true), (2, false) } });

            Assert.Equal(2, model.MorphCount);
        }

        [Fact]
        public void MorphsBefore2102_HaveNoTangentFlag()
        {
            var model = ParseOk(new ModelSpec { Version = 2001, Morphs = new[] { (3, false) } });

            Assert.Equal(1, model.MorphCount);
        }

        [Fact]
        public void UnknownBlockBeforeEnd_IsSkippedLikeTheGame()
        {
            var spec = new ModelSpec { Version = 2001, Morphs = new[] { (1, false) } };
            spec.Blocks.Add("unknown");

            Assert.Equal(1, ParseOk(spec).MorphCount);
        }

        [Fact]
        public void SkinThickness_IsReadToTheEnd()
        {
            var model = ParseOk(new ModelSpec { Version = 2100, SkinThickness = true });

            Assert.True(model.HasSkinThickness);
        }

        [Fact]
        public void TangentCountDifferentFromVertexCount_GivesNoTangents()
        {
            Assert.Null(ParseOk(new ModelSpec { TangentCount = 2 }).Tangents);
            Assert.Null(ParseOk(new ModelSpec { TangentCount = 0 }).Tangents);
        }

        [Fact]
        public void MissingRootBone_Fails()
        {
            Assert.False(ModelParser.Parse(new ModelSpec { RootBone = "Nope" }.Build()).Ok);
        }

        [Fact]
        public void MissingBoneReference_IsKept()
        {
            var model = ParseOk(new ModelSpec { BoneRefs = new[] { "Bip01", "Nope" } });

            Assert.Equal("Nope", model.BoneRefNames[1]);
        }

        [Fact]
        public void ParentIndexOutOfRange_Fails()
        {
            var spec = new ModelSpec();
            spec.Bones[1].parent = 2;

            Assert.False(ModelParser.Parse(spec.Build()).Ok);
        }

        [Fact]
        public void BoneWeightIndexOutOfRange_Fails()
        {
            Assert.False(ModelParser.Parse(new ModelSpec { WeightBoneIndex = 2 }.Build()).Ok);
        }

        [Fact]
        public void TriangleIndexOutOfRange_Fails()
        {
            Assert.False(ModelParser.Parse(new ModelSpec { SubMeshes = new[] { new[] { 0, 1, 3 } } }.Build()).Ok);
        }

        [Fact]
        public void TriangleIndexCountNotMultipleOfThree_Fails()
        {
            Assert.False(ModelParser.Parse(new ModelSpec { SubMeshes = new[] { new[] { 0, 1 } } }.Build()).Ok);
        }

        [Fact]
        public void HugeVertexCount_FailsBeforeAllocating()
        {
            var data = Bytes.Build(w =>
            {
                w.Write("CM3D2_MESH"); w.Write(1000); w.Write("m"); w.Write("Bip01");
                w.Write(1); w.Write("Bip01"); w.Write((byte)0); w.Write(-1); w.WriteFloats(0f, 0f, 0f, 0f, 0f, 0f, 1f);
                w.Write(int.MaxValue); w.Write(1); w.Write(0);
            });

            Assert.False(ModelParser.Parse(data).Ok);
        }

        [Theory]
        [InlineData(1000, 1)]
        [InlineData(2100, 1)]
        [InlineData(2100, 4)]
        [InlineData(2102, 30)]
        public void TruncatedFile_Fails(int version, int removeBytes)
        {
            var data = Bytes.Truncate(new ModelSpec { Version = version, SkinThickness = true, Morphs = new[] { (2, true) } }.Build(), removeBytes);

            Assert.False(ModelParser.Parse(data).Ok);
        }

        [Fact]
        public void WrongHeader_Fails()
        {
            Assert.False(ModelParser.Parse(Bytes.Build(w => { w.Write("CM3D2_MESH2"); w.Write(1000); })).Ok);
        }

        [Fact]
        public void OtherFileFormat_FailsWithoutItsBytesInTheMessage()
        {
            var zipHeader = new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00, 0x08, 0x00 };

            var result = ModelParser.Parse(Bytes.Concat(new byte[] { 9 }, zipHeader));

            Assert.False(result.Ok);
            Assert.DoesNotContain("PK", result.Error);
            Assert.DoesNotContain(result.Error, c => c < 0x20);
        }
    }
}
