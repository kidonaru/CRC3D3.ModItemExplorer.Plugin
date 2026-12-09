using System.Linq;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class MenuParserTests
    {
        internal static byte[] Menu(params string[][] commands) => MenuWithHeader("ヘッダー名", "acchat", "ヘッダー説明", commands);

        internal static byte[] MenuWithHeader(string name, string category, string description, params string[][] commands)
        {
            var body = Bytes.Build(w =>
            {
                foreach (var args in commands)
                {
                    w.Write((byte)args.Length);
                    foreach (var a in args)
                        w.Write(a);
                }
                w.Write((byte)0);
            });
            return Bytes.Build(w =>
            {
                w.Write("CM3D2_MENU");
                w.Write(1000);
                w.Write("path/item.txt");
                w.Write(name);
                w.Write(category);
                w.Write(description);
                w.Write(body.Length);
                w.Write(body);
            });
        }

        private static MenuData ParseOk(byte[] data)
        {
            var result = MenuParser.Parse(data);
            Assert.True(result.Ok, result.Error);
            Assert.Equal(TailKind.None, result.Tail);
            return result.Value;
        }

        [Theory]
        [InlineData(new byte[] { 1, 0 }, TailKind.StaleOverwrite)]
        [InlineData(new byte[] { 0, 0, 3, (byte)'e', (byte)'n', (byte)'d' }, TailKind.Unknown)]
        public void BytesAfterTerminator_AreClassifiedByTheZeroByte(byte[] tail, TailKind expected)
        {
            var result = MenuParser.Parse(Bytes.Concat(Menu(new[] { "additem", "a.model", "acchat" }), tail));

            Assert.True(result.Ok, result.Error);
            Assert.Equal(expected, result.Tail);
        }

        [Fact]
        public void HeaderFields_AreUsedWithoutCommands()
        {
            var menu = ParseOk(Menu());

            Assert.Equal(1000, menu.Version);
            Assert.Equal("ヘッダー名", menu.Name);
            Assert.Equal("acchat", menu.Category);
            Assert.Equal("ヘッダー説明", menu.Description);
            Assert.Null(menu.IconFile);
            Assert.Empty(menu.AddItems);
        }

        [Fact]
        public void Commands_OverrideHeaderFields()
        {
            var menu = ParseOk(Menu(
                new[] { "name", "帽子" },
                new[] { "setumei", "説明" },
                new[] { "category", "acckami" },
                new[] { "icons", "hat_i_.tex" },
                new[] { "name", "" }));

            Assert.Equal("帽子", menu.Name);
            Assert.Equal("説明", menu.Description);
            Assert.Equal("acckami", menu.Category);
            Assert.Equal("hat_i_.tex", menu.IconFile);
        }

        [Fact]
        public void CommandNames_AreCaseInsensitive()
        {
            var menu = ParseOk(Menu(new[] { "AddItem", "hat.model", "acchat" }, new[] { "Icon", "i.tex" }));

            Assert.Equal("hat.model", menu.AddItems.Single().ModelFile);
            Assert.Equal("i.tex", menu.IconFile);
        }

        [Fact]
        public void AddItems_KeepOrderAndOptionalSlot()
        {
            var menu = ParseOk(Menu(new[] { "additem", "a.model", "wear" }, new[] { "additem", "b.model" }));

            Assert.Equal(new[] { ("a.model", "wear"), ("b.model", (string)null) }, menu.AddItems.Select(a => (a.ModelFile, a.SlotName)));
        }

        [Fact]
        public void MaterialAndTextureChanges_AreRead()
        {
            var menu = ParseOk(Menu(
                new[] { "マテリアル変更", "wear", "1", "red.mate" },
                new[] { "テクスチャ変更", "wear", "0", "_MainTex", "red.tex" },
                new[] { "tex", "wear", "2", "_ShadowTex", "red_shadow.tex" }));

            var mate = menu.MaterialChanges.Single();
            Assert.Equal(("wear", 1, "red.mate"), (mate.SlotName, mate.MaterialIndex, mate.MateFile));
            Assert.Equal(
                new[] { ("wear", 0, "_MainTex", "red.tex"), ("wear", 2, "_ShadowTex", "red_shadow.tex") },
                menu.TextureChanges.Select(t => (t.SlotName, t.MaterialIndex, t.PropertyName, t.TexFile)));
        }

        [Fact]
        public void MpnMaterialIndex_IsDropped()
        {
            var menu = ParseOk(Menu(
                new[] { "マテリアル変更", "wear", "mpn=wear&mpn=skirt", "red.mate" },
                new[] { "テクスチャ変更", "wear", "mpn=wear", "_MainTex", "red.tex" }));

            Assert.Empty(menu.MaterialChanges);
            Assert.Empty(menu.TextureChanges);
        }

        [Fact]
        public void ShortTexCommand_IsIgnored()
        {
            Assert.Empty(ParseOk(Menu(new[] { "tex", "wear", "0" })).TextureChanges);
        }

        [Fact]
        public void ChangesFor_MatchesSlotCaseInsensitively()
        {
            var menu = ParseOk(Menu(
                new[] { "additem", "a.model", "accSenaka" },
                new[] { "マテリアル変更", "accsenaka", "0", "a.mate" },
                new[] { "マテリアル変更", "wear", "0", "b.mate" },
                new[] { "テクスチャ変更", "ACCSENAKA", "0", "_MainTex", "a.tex" },
                new[] { "テクスチャ変更", "wear", "0", "_MainTex", "b.tex" }));

            Assert.Equal(new[] { "a.mate" }, menu.MaterialChangesFor("accSenaka").Select(c => c.MateFile));
            Assert.Equal(new[] { "a.tex" }, menu.TextureChangesFor("accSenaka").Select(c => c.TexFile));
            Assert.Equal(2, menu.MaterialChangesFor(null).Count());
        }

        [Fact]
        public void IfIsPlugin_IsFalseSoElseBranchIsRead()
        {
            var menu = ParseOk(Menu(
                new[] { "#if", "isplugin", "in", "SomePlugin" },
                new[] { "additem", "plugin.model", "wear" },
                new[] { "#else" },
                new[] { "additem", "plain.model", "wear" },
                new[] { "#endif" },
                new[] { "icons", "after.tex" }));

            Assert.Equal("plain.model", menu.AddItems.Single().ModelFile);
            Assert.Equal("after.tex", menu.IconFile);
        }

        [Fact]
        public void IfIsPluginWithoutElse_SkipsUntilEndif()
        {
            var menu = ParseOk(Menu(
                new[] { "#if", "ISPLUGIN", "in", "isCREditSystemSupport" },
                new[] { "additem", "plugin.model", "wear" },
                new[] { "#endif" },
                new[] { "additem", "after.model", "wear" }));

            Assert.Equal("after.model", menu.AddItems.Single().ModelFile);
        }

        [Fact]
        public void IfWithOtherCondition_ChangesNothing()
        {
            var menu = ParseOk(Menu(
                new[] { "#if", "isversion", "in", "2" },
                new[] { "additem", "a.model", "wear" },
                new[] { "#endif" }));

            Assert.Equal("a.model", menu.AddItems.Single().ModelFile);
        }

        [Fact]
        public void IfWithTooFewArguments_FailsLikeTheGame()
        {
            Assert.False(MenuParser.Parse(Menu(new[] { "#if" })).Ok);
            Assert.False(MenuParser.Parse(Menu(new[] { "#if", "isplugin", "in" })).Ok);
        }

        [Fact]
        public void EndCommand_DoesNotStopReadingLikeTheGame()
        {
            var menu = ParseOk(Menu(new[] { "end" }, new[] { "additem", "a.model", "wear" }));

            Assert.Equal("a.model", menu.AddItems.Single().ModelFile);
        }

        [Fact]
        public void CommentLine_IsIgnored()
        {
            Assert.Empty(ParseOk(Menu(new[] { "//additem", "a.model", "wear" })).AddItems);
        }

        [Fact]
        public void TruncatedFile_Fails()
        {
            var data = Menu(new[] { "additem", "a.model", "wear" });
            Assert.False(MenuParser.Parse(Bytes.Truncate(data, 1)).Ok);
            Assert.False(MenuParser.Parse(Bytes.Truncate(data, 5)).Ok);
        }

        [Fact]
        public void WrongHeader_Fails()
        {
            Assert.False(MenuParser.Parse(Bytes.Build(w => w.Write("CM3D2_MENUX"))).Ok);
        }
    }

    public class PmatParserTests
    {
        [Fact]
        public void ReadsMaterialNameAndQueue()
        {
            var data = Bytes.Build(w => { w.Write("CM3D2_PMATERIAL"); w.Write(1000); w.Write(12345); w.Write("mat1"); w.Write(2600f); });

            var result = PmatParser.Parse(data);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(12345, result.Value.Hash);
            Assert.Equal("mat1", result.Value.MaterialName);
            Assert.Equal(2600f, result.Value.RenderQueue);
            Assert.Null(result.Value.ShaderName);
        }

        [Fact]
        public void TrailingShaderName_IsPartOfTheFormat()
        {
            var data = Bytes.Build(w => { w.Write("CM3D2_PMATERIAL"); w.Write(1000); w.Write(12345); w.Write("mat1"); w.Write(2600f); w.Write("CM3D2/Toony_Lighted_Trans"); });

            var result = PmatParser.Parse(data);

            Assert.True(result.Ok, result.Error);
            Assert.Equal("CM3D2/Toony_Lighted_Trans", result.Value.ShaderName);
            Assert.Equal(TailKind.None, result.Tail);
        }

        [Fact]
        public void Truncated_Fails()
        {
            var data = Bytes.Build(w => { w.Write("CM3D2_PMATERIAL"); w.Write(1000); w.Write(12345); w.Write("mat1"); w.Write((short)0); });

            Assert.False(PmatParser.Parse(data).Ok);
        }
    }
}
