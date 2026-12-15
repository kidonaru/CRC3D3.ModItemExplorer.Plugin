using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using ModItemExplorer;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal static class ComPrefabCatalog
    {
        public const string Prefix = "COM3D2_";

        private static readonly Regex SkyPart = new Regex(
            @"(?:^|_)(?:sky(?:_?night|dome|\d+)?|cloud_?\d*|sun&moon)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool IsSkyPart(string name) => SkyPart.IsMatch(name);

        public static List<BgObjectInfo> Load(IEnumerable<string> roots, Action<string> warn)
        {
            var result = new List<BgObjectInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var root in roots)
            {
                try
                {
                    var dir = new DirectoryInfo(root);
                    if (!dir.Name.Equals("Mod", StringComparison.OrdinalIgnoreCase) || dir.Parent == null)
                        continue;
                    var folder = Path.Combine(dir.Parent.FullName, "BepInEx", PrefabCacheData.DirectoryName);
                    var index = Path.Combine(folder, "index.tsv");
                    if (!File.Exists(index)) continue;
                    foreach (var line in File.ReadLines(index))
                    {
                        var fields = line.Split('\t');
                        if (fields.Length != 3 || Array.Exists(fields, InvalidName)) continue;
                        var path = Path.Combine(folder, fields[0] + ".bin");
                        if (!File.Exists(path) || !seen.Add(fields[0])) continue;
                        result.Add(new BgObjectInfo
                        {
                            officialAssetName = Prefix + fields[0],
                            category = fields[1],
                            name = fields[2],
                            cachePath = path,
                        });
                    }
                }
                catch (Exception e)
                {
                    warn($"COM3D2 の一覧を読めませんでした。{root} ({e.Message})");
                }
            }
            return result;
        }

        private static bool InvalidName(string value) =>
            string.IsNullOrWhiteSpace(value) || value == "." || value == ".."
            || value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0;
    }
}
