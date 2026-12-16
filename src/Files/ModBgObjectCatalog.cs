using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal static class ModBgObjectCatalog
    {
        public const string Extension = ".asset_bg";

        public static List<BgObjectInfo> Load(ModFileIndex index, Func<string, IEnumerable<string[]>> readRows, Action<string> warn)
        {
            var items = new List<BgObjectInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in index.FilesWithExtension(".nei").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                int bundleColumn;
                if (path.EndsWith("_photo_bg_object_list.nei", StringComparison.OrdinalIgnoreCase))
                    bundleColumn = 4;
                else if (path.EndsWith("_bg_list.nei", StringComparison.OrdinalIgnoreCase))
                    bundleColumn = 3;
                else
                    continue;

                try
                {
                    foreach (var row in readRows(path))
                    {
                        if (row.Length <= bundleColumn || string.IsNullOrEmpty(row[0]) ||
                            string.IsNullOrEmpty(row[2]) || string.IsNullOrEmpty(row[bundleColumn]))
                            continue;

                        var fileName = row[bundleColumn];
                        if (!fileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
                            fileName += Extension;
                        var bundle = index.Resolve(fileName, Path.GetDirectoryName(path));
                        if (bundle == null)
                        {
                            warn($"背景 Mod が見つかりません。{fileName} ({path})");
                            continue;
                        }
                        if (!seen.Add(fileName))
                        {
                            warn($"背景 Mod の名前が重複しています。{fileName} ({path})");
                            continue;
                        }
                        items.Add(new BgObjectInfo
                        {
                            category = row[1],
                            name = row[2],
                            neiPath = path,
                            bundlePath = bundle,
                        });
                    }
                }
                catch (Exception e)
                {
                    warn($"背景 Mod の一覧を読めませんでした。{path} ({e.Message})");
                }
            }
            return items;
        }
    }
}
