using System;
using System.Collections.Generic;
using System.Linq;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal static class ComArcCatalog
    {
        public static List<BgObjectInfo> Load(IEnumerable<string> files, Func<string, IEnumerable<string[]>> readRows,
            Action<string> warn, Func<string, long> findResource = null)
        {
            var names = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var items = new List<BgObjectInfo>();

            foreach (var row in EnabledRows("phot_bg", 4))
                Add("bg_" + row[3], "背景・" + row[1], row[2], row[3], "BG/" + row[3], "BG/2_0/" + row[3]);
            foreach (var row in EnabledRows("phot_bg_object", 5))
            {
                if (string.IsNullOrEmpty(row[3]))
                    Add("obj_" + row[4], row[1], row[2], row[4]);
                else
                    Add("obj_" + row[3].Replace('/', '_'), row[1], row[2], null,
                        "Prefab/" + row[3] + "_for25", "Prefab/" + row[3]);
            }
            foreach (var row in EnabledRows("my_room_placement_obj", 5))
                if (row[2] != "背景")
                    Add("myroom_" + row[0], "マイルーム・" + row[2], row[1], row[4],
                        string.IsNullOrEmpty(row[3]) ? null : "SceneCreativeRoom/Debug/Prefab/" + row[3]);
            return items;

            void Add(string key, string category, string label, string bundle, string path = null, string alternate = null)
            {
                if (string.IsNullOrEmpty(label) || seen.Contains(key)) return;
                string file = null;
                if (!string.IsNullOrEmpty(bundle)) names.TryGetValue(bundle + ModBgObjectCatalog.Extension, out file);
                long id = 0;
                if (file == null && path != null && findResource != null)
                {
                    id = findResource(path);
                    if (id == 0 && alternate != null) id = findResource(alternate);
                }
                if (file == null && id == 0) return;
                seen.Add(key);
                items.Add(new BgObjectInfo
                {
                    officialAssetName = ComPrefabCatalog.Prefix + key,
                    arcFile = file,
                    resourceId = id,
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
