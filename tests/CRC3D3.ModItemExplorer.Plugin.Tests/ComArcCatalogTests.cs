using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class ComArcCatalogTests
    {
        [Fact]
        public void 本体のリソースを従来の保存キーで復元し同名の背景はアーカイブを優先する()
        {
            var tables = new Dictionary<string, string[][]>
            {
                ["phot_bg_list.nei"] = new[]
                {
                    new[] { "1", "昼", "部屋", "Room" }, new[] { "2", "夜", "バー", "Bar" },
                },
                ["phot_bg_enabled_list.nei"] = new[] { new[] { "1" }, new[] { "2" } },
                ["phot_bg_object_list.nei"] = new[] { new[] { "3", "家具", "机", "Photo/Desk", "" } },
                ["phot_bg_object_enabled_list.nei"] = new[] { new[] { "3" } },
                ["my_room_placement_obj_list.nei"] = new[] { new[] { "4", "棚", "家具", "Shelf", "" } },
                ["my_room_placement_obj_enabled_list.nei"] = new[] { new[] { "4" } },
            };
            var paths = new Dictionary<string, long>
            {
                ["BG/Room"] = 10, ["BG/2_0/Bar"] = 20,
                ["Prefab/Photo/Desk"] = 30, ["Prefab/Photo/Desk_for25"] = 31,
                ["SceneCreativeRoom/Debug/Prefab/Shelf"] = 40,
            };
            var items = ComArcCatalog.Load(tables.Keys.Append("room.asset_bg"), name => tables[name],
                Assert.Fail, path => paths.GetValueOrDefault(path));

            Assert.Equal(new[] { "COM3D2_bg_Room", "COM3D2_bg_Bar", "COM3D2_obj_Photo_Desk", "COM3D2_myroom_4" },
                items.Select(i => i.assetName));
            Assert.Equal("room.asset_bg", items[0].arcFile);
            Assert.Equal(new long[] { 0, 20, 31, 40 }, items.Select(i => i.resourceId));
        }

        [Fact]
        public void 公式の三種類の一覧から保存キーとアーカイブ内のファイル名を引く()
        {
            var tables = new Dictionary<string, string[][]>
            {
                ["phot_bg_list.nei"] = new[] { new[] { "0", "昼", "部屋", "Room" } },
                ["phot_bg_enabled_list.nei"] = new[] { new[] { "0" } },
                ["phot_bg_object_list.nei"] = new[] { new[] { "25", "家具", "机", "", "Desk" } },
                ["phot_bg_object_enabled_list_pack.nei"] = new[] { new[] { "25" } },
                ["my_room_placement_obj_list.nei"] = new[] { new[] { "42", "棚", "家具", "", "Shelf" } },
                ["my_room_placement_obj_enabled_list.nei"] = new[] { new[] { "42" } },
            };
            var files = tables.Keys.Concat(new[] { "room.asset_bg", "Desk.ASSET_BG", "shelf.asset_bg" }).ToArray();
            var items = ComArcCatalog.Load(files, name => tables[name], Assert.Fail);

            Assert.Equal(new[] { "COM3D2_bg_Room", "COM3D2_obj_Desk", "COM3D2_myroom_42" },
                items.Select(i => i.assetName));
            Assert.Equal(new[] { "room.asset_bg", "Desk.ASSET_BG", "shelf.asset_bg" }, items.Select(i => i.arcFile));
            Assert.Equal(new[] { "背景・昼", "家具", "マイルーム・家具" }, items.Select(i => i.category));
            Assert.Equal(new[] { "部屋", "机", "棚" }, items.Select(i => i.name));
        }

        [Fact]
        public void 読めない追加分があっても有効かつ配置可能な項目だけを一度ずつ載せる()
        {
            var tables = new Dictionary<string, string[][]>
            {
                ["my_room_placement_obj_list.nei"] = new[]
                {
                    new[] { "1", "棚", "家具", "", "Shelf" },
                    new[] { "1", "重複", "家具", "", "shelf" },
                    new[] { "2", "背景の再掲", "背景", "", "room" },
                    new[] { "3", "未導入", "家具", "", "desk" },
                    new[] { "4", "無効", "家具", "", "shelf" },
                    new[] { "5", "リソース専用", "家具", "Shelf", "" },
                    new[] { "6" },
                    new[] { "7", "椅子", "家具", "", "chair" },
                },
                ["my_room_placement_obj_enabled_list.nei"] = new[]
                {
                    new[] { "1" }, new[] { "2" }, new[] { "3" }, new[] { "5" }, new[] { "6" },
                },
                ["my_room_placement_obj_enabled_list_dlc.nei"] = new[] { new[] { "7" } },
            };
            var files = tables.Keys.Concat(new[]
            {
                "my_room_placement_obj_enabled_list_bad.nei", "shelf.asset_bg", "room.asset_bg", "chair.asset_bg",
            }).ToArray();
            var warnings = new List<string>();
            var items = ComArcCatalog.Load(files,
                name => tables.TryGetValue(name, out var rows) ? rows : throw new InvalidDataException(), warnings.Add);

            Assert.Equal(new[] { "棚", "椅子" }, items.Select(i => i.name));
            Assert.Contains("my_room_placement_obj_enabled_list_bad.nei", Assert.Single(warnings));
        }
    }
}
