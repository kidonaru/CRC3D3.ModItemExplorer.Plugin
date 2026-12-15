using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class ModBgObjectCatalogTests
    {
        [Fact]
        public void 背景と小道具を別の列から引き同じIDの行も残す()
        {
            using var t = new TempDir();
            var room = t.File(@"部屋\PhotoBG_NEI\room_bg_list.nei");
            var objects = t.File(@"家具\list_photo_bg_object_list.NEI");
            t.File(@"別\desk.asset_bg");
            var desk = t.File(@"家具\desk.ASSET_BG");
            t.File(@"家具\chair.asset_bg");
            var background = t.File(@"部屋\room.asset_bg");
            var index = ModFileIndexBuilder.Build(new[] { t.Root }, Assert.Fail);
            var items = ModBgObjectCatalog.Load(index, path => path == room
                ? new[] { new[] { "1", "背景", "大部屋", "room", "" } }
                : new[]
                {
                    new[] { "2", "家具", "机", "", "desk", "" },
                    new[] { "2", "家具", "椅子", "", "chair.asset_bg", "" },
                }, Assert.Fail).ToDictionary(i => i.name);

            Assert.Equal(3, items.Count);
            Assert.Equal(background, items["大部屋"].bundlePath);
            Assert.Equal(objects, items["机"].neiPath);
            Assert.Equal(desk, items["机"].bundlePath);
            Assert.Equal("家具", items["机"].category);
            Assert.Equal("chair.asset_bg", items["椅子"].assetName);
        }

        [Fact]
        public void 読めない一覧や欠損や重複があっても有効な行を一度だけ載せる()
        {
            using var t = new TempDir();
            var bad = t.File("bad_bg_list.nei");
            t.File("items_photo_bg_object_list.nei");
            t.File("other.nei");
            t.File("desk.asset_bg");
            var index = ModFileIndexBuilder.Build(new[] { t.Root }, Assert.Fail);
            var warnings = new List<string>();
            var items = ModBgObjectCatalog.Load(index, path => path == bad
                ? throw new InvalidDataException()
                : new[]
                {
                    new[] { "1" },
                    new[] { "2", "家具", "欠損", "", "missing" },
                    new[] { "", "家具", "空行", "", "desk" },
                    new[] { "3", "家具", "机", "", "desk" },
                    new[] { "4", "家具", "重複", "", "DESK" },
                }, warnings.Add);

            Assert.Equal("机", Assert.Single(items).name);
            Assert.Equal(3, warnings.Count);
        }
    }
}
