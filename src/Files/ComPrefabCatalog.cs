using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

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
    }
}
