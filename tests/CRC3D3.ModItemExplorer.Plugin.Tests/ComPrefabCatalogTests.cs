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
        public void ListsInstalledBackgroundsAndPropsOnceWithStableKeys()
        {
            var root = Directory.CreateTempSubdirectory();
            try
            {
                var mod = root.CreateSubdirectory("Mod").FullName;
                var folder = root.CreateSubdirectory(Path.Combine("BepInEx", PrefabCacheData.DirectoryName)).FullName;
                File.WriteAllLines(Path.Combine(folder, "index.tsv"), new[]
                {
                    "bg_room\t背景・昼\t部屋", "obj_room\t家具\t部屋",
                    "bg_absent\t背景・夜\t部屋", "../outside\t家具\t対象外", "不正な行",
                });
                File.WriteAllText(Path.Combine(folder, "bg_room.bin"), "");
                File.WriteAllText(Path.Combine(folder, "obj_room.bin"), "");
                File.WriteAllText(Path.Combine(folder, "..", "outside.bin"), "");
                var items = ComPrefabCatalog.Load(new[] { mod, mod }, Assert.Fail);
                Assert.Equal(new[] { "COM3D2_bg_room", "COM3D2_obj_room" }, items.Select(i => i.officialAssetName));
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
