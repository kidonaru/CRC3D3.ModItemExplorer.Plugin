using UnityEngine;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class TexParserTests
    {
        private static byte[] PngHeader(int width, int height)
        {
            var b = new byte[33];
            new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(b, 0);
            b[16] = (byte)(width >> 24); b[17] = (byte)(width >> 16); b[18] = (byte)(width >> 8); b[19] = (byte)width;
            b[20] = (byte)(height >> 24); b[21] = (byte)(height >> 16); b[22] = (byte)(height >> 8); b[23] = (byte)height;
            return b;
        }

        private static byte[] Tex(int version, byte[] payload, int width = 0, int height = 0, int format = 5, Rect[] rects = null)
        {
            return Bytes.Build(w =>
            {
                w.Write("CM3D2_TEX");
                w.Write(version);
                w.Write("path/to.png");
                if (version >= 1010)
                {
                    if (version >= 1011)
                    {
                        w.Write(rects?.Length ?? 0);
                        foreach (var r in rects ?? new Rect[0])
                            w.WriteFloats(r.x, r.y, r.width, r.height);
                    }
                    w.Write(width);
                    w.Write(height);
                    w.Write(format);
                }
                w.Write(payload.Length);
                w.Write(payload);
            });
        }

        [Fact]
        public void Version1000_TakesSizeFromPngHeader()
        {
            var png = PngHeader(1024, 300);
            var result = TexParser.Parse(Tex(1000, png));

            Assert.True(result.Ok, result.Error);
            Assert.Equal(1000, result.Value.Version);
            Assert.Equal(1024, result.Value.Width);
            Assert.Equal(300, result.Value.Height);
            Assert.Equal(TextureFormat.ARGB32, result.Value.Format);
            Assert.Null(result.Value.UvRects);
            Assert.Equal(png, result.Value.Data);
            Assert.Equal(TailKind.None, result.Tail);
            Assert.Equal(0, result.TailBytes);
        }

        [Fact]
        public void Version1000_PayloadTooShortForPngHeader_Fails()
        {
            Assert.False(TexParser.Parse(Tex(1000, new byte[10])).Ok);
        }

        [Fact]
        public void Version1010_ReadsSizeAndFormatFromHeader()
        {
            var result = TexParser.Parse(Tex(1010, new byte[] { 1, 2, 3 }, 64, 32, (int)TextureFormat.RGB24));

            Assert.True(result.Ok, result.Error);
            Assert.Equal(64, result.Value.Width);
            Assert.Equal(32, result.Value.Height);
            Assert.Equal(TextureFormat.RGB24, result.Value.Format);
            Assert.Null(result.Value.UvRects);
            Assert.Equal(new byte[] { 1, 2, 3 }, result.Value.Data);
        }

        [Fact]
        public void Version1011_ReadsUvRects()
        {
            var rects = new[] { new Rect(0f, 0.5f, 0.25f, 0.5f), new Rect(0.5f, 0f, 0.5f, 1f) };
            var result = TexParser.Parse(Tex(1011, new byte[8], 16, 16, (int)TextureFormat.DXT5, rects));

            Assert.True(result.Ok, result.Error);
            Assert.Equal(rects, result.Value.UvRects);
            Assert.Equal(TextureFormat.DXT5, result.Value.Format);
            Assert.Equal(16, result.Value.Width);
        }

        [Theory]
        [InlineData(TextureFormat.ARGB32)]
        [InlineData(TextureFormat.RGB24)]
        [InlineData(TextureFormat.DXT1)]
        [InlineData(TextureFormat.DXT5)]
        public void SupportedFormats_Succeed(TextureFormat format)
        {
            Assert.True(TexParser.Parse(Tex(1010, new byte[4], 4, 4, (int)format)).Ok);
        }

        [Theory]
        [InlineData(TextureFormat.RGBA32)]
        [InlineData(TextureFormat.BC7)]
        public void OtherFormats_Fail(TextureFormat format)
        {
            var result = TexParser.Parse(Tex(1010, new byte[4], 4, 4, (int)format));

            Assert.False(result.Ok);
            Assert.Null(result.Value);
        }

        [Fact]
        public void WrongHeader_Fails()
        {
            var data = Bytes.Build(w => { w.Write("CM3D2_MESH"); w.Write(1000); });
            Assert.False(TexParser.Parse(data).Ok);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        [InlineData(40)]
        public void TruncatedFile_FailsWithoutThrowing(int removeBytes)
        {
            var data = Bytes.Truncate(Tex(1011, PngHeader(8, 8), 8, 8), removeBytes);
            var result = TexParser.Parse(data);

            Assert.False(result.Ok);
            Assert.False(string.IsNullOrEmpty(result.Error));
        }

        [Fact]
        public void HugeRectCount_FailsBeforeAllocating()
        {
            var data = Bytes.Build(w => { w.Write("CM3D2_TEX"); w.Write(1011); w.Write(""); w.Write(int.MaxValue); });
            Assert.False(TexParser.Parse(data).Ok);
        }

        [Fact]
        public void EmptyAndNullInput_Fail()
        {
            Assert.False(TexParser.Parse(new byte[0]).Ok);
            Assert.False(TexParser.Parse(null).Ok);
        }

        [Theory]
        [InlineData(new byte[] { 0, 0, 3, (byte)'e', (byte)'n', (byte)'d' }, TailKind.StaleOverwrite)]
        [InlineData(new byte[] { 3, (byte)'e', (byte)'n', (byte)'d' }, TailKind.StaleOverwrite)]
        [InlineData(new byte[] { (byte)'n', (byte)'d' }, TailKind.StaleOverwrite)]
        [InlineData(new byte[] { (byte)'d' }, TailKind.StaleOverwrite)]
        [InlineData(new byte[] { 9, (byte)'e', (byte)'n', (byte)'d' }, TailKind.Unknown)]
        [InlineData(new byte[] { 1, 2, 3 }, TailKind.Unknown)]
        public void BytesAfterLogicalEnd_AreClassified(byte[] tail, TailKind expected)
        {
            var result = TexParser.Parse(Bytes.Concat(Tex(1010, new byte[4], 4, 4), tail));

            Assert.True(result.Ok, result.Error);
            Assert.Equal(expected, result.Tail);
            Assert.Equal(tail.Length, result.TailBytes);
        }

        [Fact]
        public void InvalidUtf8InString_IsAcceptedLikeBinaryReader()
        {
            var data = Bytes.Build(w =>
            {
                w.Write("CM3D2_TEX");
                w.Write(1010);
                w.Write((byte)2);
                w.Write(new byte[] { 0xFF, 0xFE });
                w.Write(4); w.Write(4); w.Write(5);
                w.Write(0);
            });
            Assert.True(TexParser.Parse(data).Ok);
        }
    }
}
