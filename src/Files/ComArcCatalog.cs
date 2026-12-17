using System;
using System.Collections.Generic;
using System.Linq;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal static class ComArcCatalog
    {
        public static List<BgObjectInfo> Load(IEnumerable<string> files, Func<string, IEnumerable<string[]>> readRows,
            Action<string> warn)
        {
            var names = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var items = new List<BgObjectInfo>();

            foreach (var row in EnabledRows("phot_bg", 4))
                Add("bg_" + row[3], "背景・" + row[1], row[2], row[3]);
            foreach (var row in EnabledRows("phot_bg_object", 5))
                Add("obj_" + row[4], row[1], row[2], row[4]);
            foreach (var row in EnabledRows("my_room_placement_obj", 5))
                if (row[2] != "背景")
                    Add("myroom_" + row[0], "マイルーム・" + row[2], row[1], row[4]);
            return items;

            void Add(string key, string category, string label, string bundle)
            {
                if (string.IsNullOrEmpty(label) || string.IsNullOrEmpty(bundle) ||
                    !names.TryGetValue(bundle + ModBgObjectCatalog.Extension, out var file) || !seen.Add(key))
                    return;
                items.Add(new BgObjectInfo
                {
                    officialAssetName = ComPrefabCatalog.Prefix + key,
                    arcFile = file,
                    category = category,
                    name = label,
                });
            }

            IEnumerable<string[]> EnabledRows(string stem, int columns)
            {
                if (!names.TryGetValue(stem + "_list.nei", out var list)) yield break;
                var enabled = new HashSet<int>();
                var baseFile = stem + "_enabled_list.nei";
                var extraPrefix = stem + "_enabled_list_";
                foreach (var file in names)
                {
                    var extra = file.StartsWith(extraPrefix, StringComparison.OrdinalIgnoreCase) &&
                        file.EndsWith(".nei", StringComparison.OrdinalIgnoreCase);
                    if (!extra && !file.Equals(baseFile, StringComparison.OrdinalIgnoreCase))
                        continue;
                    foreach (var row in Read(file))
                        if (row.Length > 0 && int.TryParse(row[0], out var id))
                            enabled.Add(id);
                }
                foreach (var row in Read(list))
                    if (row.Length >= columns && int.TryParse(row[0], out var id) && enabled.Contains(id))
                        yield return row;
            }

            string[][] Read(string file)
            {
                try
                {
                    return readRows(file).ToArray();
                }
                catch (Exception e)
                {
                    warn($"COM3D2 の一覧を読めませんでした。{file} ({e.Message})");
                    return Array.Empty<string[]>();
                }
            }
        }
    }
}
