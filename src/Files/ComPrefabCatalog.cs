using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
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

        public static string ResolveDirectory(string configured, Func<string, string> readInstallPath = null)
        {
            if (!string.IsNullOrWhiteSpace(configured)) return configured.Trim();

            readInstallPath ??= ReadInstallPath;
            const string key = @"Software\KISS\カスタムオーダーメイド3D2";
            var path = readInstallPath(key + ".5");
            if (string.IsNullOrWhiteSpace(path)) path = readInstallPath(key);
            return path?.Trim() ?? "";
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegGetValueW(IntPtr key, string subKey, string value, uint flags,
            IntPtr type, StringBuilder data, ref uint size);

        private static string ReadInstallPath(string subKey)
        {
            var currentUser = new IntPtr(unchecked((int)0x80000001));
            const uint RrfRtRegSz = 0x00000002;
            uint size = 0;
            if (RegGetValueW(currentUser, subKey, "InstallPath", RrfRtRegSz, IntPtr.Zero, null, ref size) != 0 || size == 0)
                return null;
            var data = new StringBuilder((int)size / sizeof(char));
            return RegGetValueW(currentUser, subKey, "InstallPath", RrfRtRegSz, IntPtr.Zero, data, ref size) == 0
                ? data.ToString() : null;
        }

        public static List<BgObjectInfo> Load(string root, Action<string> warn)
        {
            var result = new List<BgObjectInfo>();
            if (string.IsNullOrWhiteSpace(root)) return result;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var folder = Path.Combine(root, "BepInEx", PrefabCacheData.DirectoryName);
                var index = Path.Combine(folder, "index.tsv");
                if (!File.Exists(index)) return result;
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
            return result;
        }

        private static bool InvalidName(string value) =>
            string.IsNullOrWhiteSpace(value) || value == "." || value == ".."
            || value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0;
    }
}
