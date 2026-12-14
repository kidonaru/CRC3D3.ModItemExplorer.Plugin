using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class MateParserTests
    {
        internal static byte[] Mate(string name, Action<BinaryWriter> body, string shader = "CM3D2/Toony_Lighted", Action<BinaryWriter> afterNames = null)
        {
            return Bytes.Build(w =>
            {
                w.Write("CM3D2_MATERIAL");
                w.Write(1000);
                w.Write(name);
                WriteBody(w, name, shader, body, afterNames);
            });
        }

        internal static void WriteBody(BinaryWriter w, string name, string shader, Action<BinaryWriter> body, Action<BinaryWriter> afterNames = null)
        {
            w.Write(name);
            w.Write(shader);
            w.Write("CM3D2__Toony_Lighted");
            afterNames?.Invoke(w);
            body?.Invoke(w);
            w.Write("end");
        }

        [Fact]
        public void CubeKeepsFollowingPropertiesAligned()
        {
            var result = MateParser.Parse(Mate("mat", w =>
            {
                w.Write("tex"); w.Write("_Cube"); w.Write("cube"); w.Write("sky"); w.Write("sky.png");
                w.WriteFloats(0, 0, 1, 1);
                w.Write("f"); w.Write("_Gloss"); w.Write(0.7f);
            }));

            Assert.True(result.Ok, result.Error);
            Assert.Equal(MatePropertyKind.Cube, result.Value.Properties[0].Kind);
            Assert.Equal("sky", result.Value.Properties[0].TextureName);
            Assert.Equal(0.7f, result.Value.Properties[1].Float);
        }

        [Fact]
        public void ReadsEveryPropertyKind()
        {
            var data = Mate("mat1", w =>
            {
                w.Write("tex"); w.Write("_MainTex"); w.Write("tex2d"); w.Write("body_tex"); w.Write("assets/body_tex.png");
                w.WriteFloats(0.1f, 0.2f, 2f, 3f);
                w.Write("tex"); w.Write("_ShadowTex"); w.Write("null");
                w.Write("tex"); w.Write("_RenderTex"); w.Write("texRT"); w.Write("rt"); w.Write("rt2");
                w.Write("col"); w.Write("_Color"); w.WriteFloats(1f, 0.5f, 0.25f, 0.75f);
                w.Write("vec"); w.Write("_Vec"); w.WriteFloats(1f, 2f, 3f, 4f);
                w.Write("f"); w.Write("_Shininess"); w.Write(0.5f);
                w.Write("range"); w.Write("_Cutoff"); w.Write(0.3f);
                w.Write("tex_offset"); w.Write("_MainTex"); w.WriteFloats(0.4f, 0.6f);
                w.Write("tex_scale"); w.Write("_MainTex"); w.WriteFloats(5f, 6f);
            });

            var result = MateParser.Parse(data);

            Assert.True(result.Ok, result.Error);
            var mate = result.Value;
            Assert.Equal("mat1", mate.Name);
            Assert.Equal("CM3D2/Toony_Lighted", mate.ShaderName);
            Assert.Equal("CM3D2__Toony_Lighted", mate.DefMaterialName);
            Assert.Null(mate.ManualRenderQueue);
            var p = mate.Properties;
            Assert.Equal(
                new[] { MatePropertyKind.Tex2D, MatePropertyKind.TexNull, MatePropertyKind.TexRT, MatePropertyKind.Color, MatePropertyKind.Vector,
                        MatePropertyKind.Float, MatePropertyKind.Range, MatePropertyKind.TexOffset, MatePropertyKind.TexScale },
                p.Select(x => x.Kind));
            Assert.Equal("_MainTex", p[0].Name);
            Assert.Equal("body_tex", p[0].TextureName);
            Assert.Equal(new Vector2(0.1f, 0.2f), p[0].Offset);
            Assert.Equal(new Vector2(2f, 3f), p[0].Scale);
            Assert.Equal("_ShadowTex", p[1].Name);
            Assert.Equal("_RenderTex", p[2].Name);
            Assert.Equal(new Vector4(1f, 0.5f, 0.25f, 0.75f), p[3].Value);
            Assert.Equal(new Vector4(1f, 2f, 3f, 4f), p[4].Value);
            Assert.Equal(0.5f, p[5].Float);
            Assert.Equal(0.3f, p[6].Float);
            Assert.Equal(new Vector2(0.4f, 0.6f), p[7].Offset);
            Assert.Equal(new Vector2(5f, 6f), p[8].Scale);
            Assert.Equal(TailKind.None, result.Tail);
        }

        [Fact]
        public void ReadsKeywords()
        {
            var data = Mate("mat1", w =>
            {
                w.Write("keyword"); w.Write("unused"); w.Write(2);
                w.Write("_ALPHATEST_ON"); w.Write(true);
                w.Write("_NORMALMAP"); w.Write(false);
                w.Write("f"); w.Write("_Cutoff"); w.Write(0.5f);
            });

            var result = MateParser.Parse(data);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(new[] { ("_ALPHATEST_ON", true), ("_NORMALMAP", false) }, result.Value.Keywords.Select(k => (k.Key, k.Value)));
            Assert.Single(result.Value.Properties);
        }

        [Fact]
        public void Gp03WithQueue_ReadsManualRenderQueue()
        {
            var data = Mate("gp03_mat", null, afterNames: w => { w.Write(true); w.Write(2500f); });

            var result = MateParser.Parse(data);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(2500f, result.Value.ManualRenderQueue);
        }

        [Fact]
        public void Gp03WithoutQueue_HasNoManualRenderQueue()
        {
            var data = Mate("gp03_mat", null, afterNames: w => w.Write(false));

            var result = MateParser.Parse(data);

            Assert.True(result.Ok, result.Error);
            Assert.Null(result.Value.ManualRenderQueue);
            Assert.Equal(TailKind.None, result.Tail);
        }

        [Fact]
        public void NonGp03Name_DoesNotReadQueueFlag()
        {
            var data = Mate("crc_gp03_mat", w => { w.Write("f"); w.Write("_X"); w.Write(1f); });

            var result = MateParser.Parse(data);

            Assert.True(result.Ok, result.Error);
            Assert.Null(result.Value.ManualRenderQueue);
            Assert.Equal("_X", result.Value.Properties.Single().Name);
        }

        [Fact]
        public void UnknownPropertyType_IsSkippedLikeTheGame()
        {
            var data = Mate("mat1", w =>
            {
                w.Write("bogus"); w.Write("_Bogus");
                w.Write("f"); w.Write("_X"); w.Write(2f);
            });

            var result = MateParser.Parse(data);

            Assert.True(result.Ok, result.Error);
            Assert.Equal("_X", result.Value.Properties.Single().Name);
        }

        [Fact]
        public void UnknownTextureKind_AddsNoProperty()
        {
            var data = Mate("mat1", w =>
            {
                w.Write("tex"); w.Write("_MainTex"); w.Write("unknown");
                w.Write("f"); w.Write("_X"); w.Write(2f);
            });

            var result = MateParser.Parse(data);

            Assert.True(result.Ok, result.Error);
            Assert.Equal("_X", result.Value.Properties.Single().Name);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        [InlineData(10)]
        public void TruncatedFile_Fails(int removeBytes)
        {
            var data = Bytes.Truncate(Mate("mat1", w => { w.Write("col"); w.Write("_Color"); w.WriteFloats(1f, 1f, 1f, 1f); }), removeBytes);

            Assert.False(MateParser.Parse(data).Ok);
        }

        [Fact]
        public void WrongHeader_Fails()
        {
            var result = MateParser.Parse(Bytes.Build(w => w.Write("CM3D2_MATERIAL2")));

            Assert.False(result.Ok);
            Assert.Contains("CM3D2_MATERIAL2", result.Error);
        }


        [Fact]
        public void LeftoverOfLongerOldContent_IsStaleOverwrite()
        {
            var data = Bytes.Concat(Mate("mat1", null), Bytes.Build(w => { w.Write("f"); w.Write("_Old"); w.Write(1f); w.Write("end"); }));

            var result = MateParser.Parse(data);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(TailKind.StaleOverwrite, result.Tail);
            Assert.Equal(15, result.TailBytes);
        }

        [Theory]
        [InlineData(new byte[] { (byte)'n', (byte)'d' }, TailKind.StaleOverwrite)]
        [InlineData(new byte[] { (byte)'d' }, TailKind.StaleOverwrite)]
        [InlineData(new byte[] { 9, (byte)'e', (byte)'n', (byte)'d' }, TailKind.Unknown)]
        [InlineData(new byte[] { 1, 2, 3 }, TailKind.Unknown)]
        public void BytesAfterEnd_AreClassifiedByTheEndString(byte[] tail, TailKind expected)
        {
            var result = MateParser.Parse(Bytes.Concat(Mate("mat1", null), tail));

            Assert.True(result.Ok, result.Error);
            Assert.Equal(expected, result.Tail);
            Assert.Equal(tail.Length, result.TailBytes);
        }
    }
}
