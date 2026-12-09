using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class MenuCatalogTests
    {
        private static byte[] PlaceableMenu(string name, string model = "item.model", string icon = "item_i_.tex") =>
            MenuParserTests.MenuWithHeader(name, "acchat", "説明", new[] { "additem", model, "acchat" }, new[] { "icons", icon });

        private static MenuCatalog Load(TempDir t, List<string> warnings, string cachePath = null)
        {
            var index = ModFileIndexBuilder.Build(new[] { t.Combine("Mod") }, warnings.Add);
            return new MenuCatalogLoader(cachePath, warnings.Add).Load(index);
        }

        [Fact]
        public void PlaceableMenus_BecomeItems()
        {
            using var t = new TempDir();
            var path = t.File(@"Mod\Hat\Red\hat_red.menu", PlaceableMenu("赤い帽子", "hat.model", "hat_i_.tex"));

            var catalog = Load(t, new List<string>());

            var item = catalog.Items.Single();
            Assert.Equal(path, item.Path);
            Assert.Equal("hat_red.menu", item.FileName);
            Assert.Equal("赤い帽子", item.Name);
            Assert.Equal("acchat", item.Category);
            Assert.Equal("説明", item.Description);
            Assert.Equal("hat_i_.tex", item.IconFile);
            Assert.Equal("hat.model", item.ModelFile);
            Assert.Equal(@"Hat\Red", item.Folder);
            Assert.Equal(0, item.RootIndex);
        }

        [Fact]
        public void MenusWithoutModel_AndBrokenMenus_AreLeftOut()
        {
            using var t = new TempDir();
            t.File(@"Mod\ok.menu", PlaceableMenu("ok"));
            t.File(@"Mod\icon_only.menu", MenuParserTests.Menu(new[] { "icons", "x.tex" }));
            t.File(@"Mod\broken.menu", new byte[] { 1, 2, 3 });
            var warnings = new List<string>();

            var catalog = Load(t, warnings);

            Assert.Equal(new[] { "ok.menu" }, catalog.Items.Select(i => i.FileName));
            Assert.Contains(warnings, w => w.Contains("broken.menu"));
        }

        [Fact]
        public void Progress_CountsEveryMenu()
        {
            using var t = new TempDir();
            t.File(@"Mod\a.menu", PlaceableMenu("a"));
            t.File(@"Mod\b.menu", MenuParserTests.Menu());
            t.File(@"Mod\c.model");
            var loader = new MenuCatalogLoader(null, _ => { });

            loader.Load(ModFileIndexBuilder.Build(new[] { t.Combine("Mod") }, _ => { }));

            Assert.Equal(2, loader.Total);
            Assert.Equal(2, loader.Processed);
        }

        [Fact]
        public async Task StartAsync_BuildsIndexAndCatalog()
        {
            using var t = new TempDir();
            t.File(@"Mod\a.menu", PlaceableMenu("a", "a.model"));
            t.File(@"Mod\a.model");

            var catalog = await new MenuCatalogLoader(null, _ => { }).StartAsync(new[] { t.Combine("Mod") });

            Assert.Equal("a", catalog.Items.Single().Name);
            Assert.NotNull(catalog.Index.Resolve(catalog.Items.Single().ModelFile, null));
        }

        [Fact]
        public void FolderTree_FollowsRelativeFolders()
        {
            using var t = new TempDir();
            t.File(@"Mod\top.menu", PlaceableMenu("top"));
            t.File(@"Mod\Hat\b.menu", PlaceableMenu("b"));
            t.File(@"Mod\Hat\Red\c.menu", PlaceableMenu("c"));
            t.File(@"Mod\Acc\d.menu", PlaceableMenu("d"));

            var catalog = Load(t, new List<string>());

            var root = catalog.Roots.Single();
            Assert.Equal(t.Combine("Mod"), root.Name);
            Assert.Equal(4, root.TotalCount);
            Assert.Equal(new[] { "top.menu" }, root.Items.Select(i => i.FileName));
            Assert.Equal(new[] { "Acc", "Hat" }, root.Children.Select(c => c.Name));
            var hat = root.Children[1];
            Assert.Equal("Hat", hat.Folder);
            Assert.Equal(2, hat.TotalCount);
            var red = hat.Children.Single();
            Assert.Equal(@"Hat\Red", red.Folder);
            Assert.Equal(new[] { "c.menu" }, red.Items.Select(i => i.FileName));
            var ids = new[] { root.Id, hat.Id, red.Id, root.Children[0].Id };
            Assert.Equal(ids.Length, ids.Distinct().Count());
        }

        [Fact]
        public void Search_MatchesNameOrFileNameWithWildcardsIgnoringCase()
        {
            using var t = new TempDir();
            t.File(@"Mod\Hat\hat_red.menu", PlaceableMenu("赤い帽子"));
            t.File(@"Mod\Hat\hat_blue.menu", PlaceableMenu("青い帽子"));
            t.File(@"Mod\HatBand\band.menu", PlaceableMenu("リボン"));

            var catalog = Load(t, new List<string>());

            Assert.Equal(new[] { "hat_blue.menu", "hat_red.menu" }, catalog.Search("HAT_").Select(i => i.FileName));
            Assert.Equal(new[] { "hat_red.menu" }, catalog.Search("赤").Select(i => i.FileName));
            Assert.Equal(new[] { "hat_blue.menu", "hat_red.menu" }, catalog.Search("hat_*.menu").Select(i => i.FileName));
            Assert.Equal(new[] { "hat_red.menu" }, catalog.Search("hat_?ed").Select(i => i.FileName));
            Assert.Empty(catalog.Search("hat.red"));
            Assert.Equal(3, catalog.Search("").Count);

            var hatFolder = catalog.Roots[0].Children.Single(c => c.Name == "Hat");
            Assert.Equal(new[] { "hat_blue.menu", "hat_red.menu" }, catalog.Search(null, hatFolder).Select(i => i.FileName));
        }

        [Fact]
        public void Cache_IsUsedWhileSizeAndTimeMatch()
        {
            using var t = new TempDir();
            var cache = t.Combine(@"cache\menu.cache");
            var path = t.File(@"Mod\a.menu", PlaceableMenu("old1"));
            var time = new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(path, time);
            Load(t, new List<string>(), cache);

            File.WriteAllBytes(path, PlaceableMenu("new1"));
            File.SetLastWriteTimeUtc(path, time);

            Assert.Equal("old1", Load(t, new List<string>(), cache).Items.Single().Name);
        }

        [Fact]
        public void Cache_IsRefreshedWhenTimeChanges()
        {
            using var t = new TempDir();
            var cache = t.Combine(@"cache\menu.cache");
            var path = t.File(@"Mod\a.menu", PlaceableMenu("old1"));
            File.SetLastWriteTimeUtc(path, new DateTime(2025, 1, 2, 0, 0, 0, DateTimeKind.Utc));
            Load(t, new List<string>(), cache);

            File.WriteAllBytes(path, PlaceableMenu("new1"));
            File.SetLastWriteTimeUtc(path, new DateTime(2025, 1, 3, 0, 0, 0, DateTimeKind.Utc));

            Assert.Equal("new1", Load(t, new List<string>(), cache).Items.Single().Name);
            Assert.Equal("new1", Load(t, new List<string>(), cache).Items.Single().Name);
        }

        [Fact]
        public void Cache_IsRefreshedWhenSizeChanges()
        {
            using var t = new TempDir();
            var cache = t.Combine(@"cache\menu.cache");
            var path = t.File(@"Mod\a.menu", PlaceableMenu("old"));
            var time = new DateTime(2025, 1, 2, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(path, time);
            Load(t, new List<string>(), cache);

            File.WriteAllBytes(path, PlaceableMenu("longer"));
            File.SetLastWriteTimeUtc(path, time);

            Assert.Equal("longer", Load(t, new List<string>(), cache).Items.Single().Name);
        }

        [Fact]
        public void Cache_ForgetsDeletedAndPicksUpAddedMenus()
        {
            using var t = new TempDir();
            var cache = t.Combine(@"cache\menu.cache");
            var a = t.File(@"Mod\a.menu", PlaceableMenu("a"));
            Load(t, new List<string>(), cache);

            File.Delete(a);
            t.File(@"Mod\b.menu", PlaceableMenu("b"));

            Assert.Equal(new[] { "b" }, Load(t, new List<string>(), cache).Items.Select(i => i.Name));
        }

        [Fact]
        public void Cache_RoundTripsEveryField()
        {
            using var t = new TempDir();
            var cache = t.Combine("menu.cache");
            var entries = new[]
            {
                new MenuCacheEntry
                {
                    Path = @"X:\Mod\a.menu", Size = 123, LastWriteTicks = 456,
                    Item = new MenuItem { Name = "名前", Category = "acchat", Description = "説明", IconFile = null, ModelFile = "a.model" },
                },
                new MenuCacheEntry { Path = @"X:\Mod\b.menu", Size = 1, LastWriteTicks = 2 },
            };

            MenuCache.Write(cache, entries);
            var read = MenuCache.Read(cache, _ => throw new Exception("警告は出ないはず"));

            var a = read[@"x:\mod\A.MENU"];
            Assert.Equal((123L, 456L), (a.Size, a.LastWriteTicks));
            Assert.Equal(("名前", "acchat", "説明", (string)null, "a.model"), (a.Item.Name, a.Item.Category, a.Item.Description, a.Item.IconFile, a.Item.ModelFile));
            Assert.Null(read[@"X:\Mod\b.menu"].Item);
            Assert.False(File.Exists(cache + ".tmp"));
        }

        [Fact]
        public void Cache_WithOtherFormatVersion_IsIgnored()
        {
            using var t = new TempDir();
            var cache = t.Combine("menu.cache");
            MenuCache.Write(cache, new[] { new MenuCacheEntry { Path = "a", Size = 1, LastWriteTicks = 2 } });
            var bytes = File.ReadAllBytes(cache);
            var versionOffset = 1 + "CRC3D3.ModItemExplorer.MenuCache".Length;
            BitConverter.GetBytes(MenuCache.FormatVersion + 1).CopyTo(bytes, versionOffset);
            File.WriteAllBytes(cache, bytes);
            var warnings = new List<string>();

            Assert.Empty(MenuCache.Read(cache, warnings.Add));
            Assert.Empty(warnings);
        }

        [Fact]
        public void BrokenCache_WarnsAndIsRebuilt()
        {
            using var t = new TempDir();
            var cache = t.Combine(@"cache\menu.cache");
            t.File(@"Mod\a.menu", PlaceableMenu("a"));
            Load(t, new List<string>(), cache);
            var bytes = File.ReadAllBytes(cache);
            File.WriteAllBytes(cache, bytes.AsSpan(0, bytes.Length - 3).ToArray());
            var warnings = new List<string>();

            Assert.Equal("a", Load(t, warnings, cache).Items.Single().Name);
            Assert.Single(warnings);
            Assert.Single(MenuCache.Read(cache, _ => throw new Exception("作り直したキャッシュは読めるはず")));
        }
    }
}
