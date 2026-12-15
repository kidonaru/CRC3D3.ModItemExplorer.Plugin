using System.IO;
using System.Linq;
using ModItemExplorer;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class ComPrefabCatalogTests
    {
        [Theory]
        [InlineData("Sky", true)]
        [InlineData("sky002", true)]
        [InlineData("ER_Sky_Night", true)]
        [InlineData("WBeach_SkyNight", true)]
        [InlineData("Campsite_Cloud", true)]
        [InlineData("Park_Cloud01", true)]
        [InlineData("WBeach_Trans_Cloud_001", true)]
        [InlineData("Park_Sun&Moon", true)]
        [InlineData("WBeach_Trans_TableShadowSunset", false)]
        [InlineData("OpenCafe001", false)]
        [InlineData("Whisky", false)]
        public void IdentifiesSkyMeshes(string name, bool expected)
        {
            Assert.Equal(expected, ComPrefabCatalog.IsSkyPart(name));
        }

        [Fact]
        public void ExplicitDirectoryTakesPriorityEvenWhenItsCacheIsMissing()
        {
            var path = ComPrefabCatalog.ResolveDirectory(@"D:\Games\COM3D2", _ => @"E:\COM3D2");
            Assert.Equal(@"D:\Games\COM3D2", path);
        }

        [Fact]
        public void AutomaticDirectoryPrefers25AndFallsBackTo2()
        {
            string ReadPath(string key) => key.EndsWith("3D2.5") ? @"E:\COM3D2_5" : @"D:\COM3D2";
            Assert.Equal(@"E:\COM3D2_5", ComPrefabCatalog.ResolveDirectory("", ReadPath));
            Assert.Equal(@"D:\COM3D2", ComPrefabCatalog.ResolveDirectory("  ",
                key => key.EndsWith("3D2") ? @"D:\COM3D2" : null));
        }

        [Fact]
        public void MissingRegistrationLeavesCatalogEmpty()
        {
            var path = ComPrefabCatalog.ResolveDirectory("", _ => null);
            Assert.Empty(ComPrefabCatalog.Load(path, Assert.Fail));
        }

        [Fact]
        public void ListsInstalledBackgroundsPropsAndMyRoomItemsOnceWithStableKeys()
        {
            var root = Directory.CreateTempSubdirectory();
            try
            {
                var folder = root.CreateSubdirectory(Path.Combine("BepInEx", PrefabCacheData.DirectoryName)).FullName;
                File.WriteAllLines(Path.Combine(folder, "index.tsv"), new[]
                {
                    "bg_room\t背景・昼\t部屋", "obj_room\t家具\t部屋",
                    "myroom_42\tマイルーム・家具\t部屋",
                    "bg_room\t背景・昼\t重複", "bg_absent\t背景・夜\t部屋", "../outside\t家具\t対象外", "不正な行",
                });
                File.WriteAllText(Path.Combine(folder, "bg_room.bin"), "");
                File.WriteAllText(Path.Combine(folder, "obj_room.bin"), "");
                File.WriteAllText(Path.Combine(folder, "myroom_42.bin"), "");
                File.WriteAllText(Path.Combine(folder, "..", "outside.bin"), "");
                var items = ComPrefabCatalog.Load(root.FullName, Assert.Fail);
                Assert.Equal(new[] { "COM3D2_bg_room", "COM3D2_obj_room", "COM3D2_myroom_42" },
                    items.Select(i => i.officialAssetName));
                Assert.Equal("マイルーム・家具", items[2].category);
                Assert.Equal("背景・昼", items[0].category);
                Assert.Equal("部屋", items[0].name);
                Assert.Equal(Path.Combine(folder, "obj_room.bin"), Path.GetFullPath(items[1].cachePath));
            }
            finally
            {
                root.Delete(true);
            }
        }
    }
}
