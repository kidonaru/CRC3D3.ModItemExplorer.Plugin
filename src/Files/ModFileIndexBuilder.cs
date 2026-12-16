using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class ModFileIndexBuilder
    {
        public static ModFileIndex BuildForGames(string crcDirectory, string com3d2Directory, Action<string> warn)
        {
            var local = Path.Combine(crcDirectory, "Mod");
            try
            {
                Directory.CreateDirectory(local);
            }
            catch (Exception e)
            {
                warn($"Mod フォルダーを作れませんでした。{local} ({e.Message})");
            }

            var roots = new List<string> { local };
            if (!string.IsNullOrWhiteSpace(com3d2Directory))
            {
                var mod = Path.Combine(com3d2Directory, "Mod");
                if (Directory.Exists(mod) && !string.Equals(mod, local, StringComparison.OrdinalIgnoreCase))
                    roots.Add(mod);
            }
            return Build(roots, warn);
        }

        /// <summary>
        /// roots の下を全部たどって索引を作る。時間がかかるのでワーカースレッドで呼ぶ。
        /// ディレクトリのシンボリックリンクとジャンクションはたどるが、同じ実体のディレクトリは 2 度たどらない。
        /// 読めないディレクトリは warn に知らせて飛ばす
        /// </summary>
        public static ModFileIndex Build(IEnumerable<string> roots, Action<string> warn)
        {
            var rootList = new List<string>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var lists = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var stack = new Stack<(string path, string realPath)>();

            foreach (var root in roots)
            {
                var fullRoot = Path.GetFullPath(root);
                if (fullRoot.Length > Path.GetPathRoot(fullRoot).Length)
                    fullRoot = fullRoot.TrimEnd(Path.DirectorySeparatorChar);
                if (!Directory.Exists(fullRoot))
                {
                    warn($"Mod フォルダーがありません: {fullRoot}");
                    continue;
                }
                var realRoot = RealPath(fullRoot);
                if (realRoot == null)
                {
                    warn($"Mod フォルダーの実体を調べられません: {fullRoot}");
                    continue;
                }
                rootList.Add(fullRoot);
                stack.Push((fullRoot, realRoot));

                while (stack.Count > 0)
                {
                    var (dir, realDir) = stack.Pop();
                    if (!visited.Add(realDir))
                        continue;
                    IEnumerable<FileSystemInfo> entries;
                    try
                    {
                        entries = new DirectoryInfo(dir).GetFileSystemInfos();
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException)
                    {
                        warn($"フォルダーを読めないので飛ばします: {dir} ({e.Message})");
                        continue;
                    }
                    foreach (var entry in entries)
                    {
                        if (entry is DirectoryInfo)
                        {
                            var realChild = (entry.Attributes & FileAttributes.ReparsePoint) != 0
                                ? RealPath(entry.FullName)
                                : Path.Combine(realDir, entry.Name);
                            if (realChild == null)
                                warn($"リンク先を調べられないので飛ばします: {entry.FullName}");
                            else
                                stack.Push((entry.FullName, realChild));
                            continue;
                        }
                        if (!lists.TryGetValue(entry.Name, out var list))
                            lists[entry.Name] = list = new List<string>(1);
                        list.Add(entry.FullName);
                    }
                }
            }

            var pathsByName = new Dictionary<string, string[]>(lists.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var pair in lists)
            {
                var paths = pair.Value.ToArray();
                Array.Sort(paths, StringComparer.OrdinalIgnoreCase);
                pathsByName.Add(pair.Key, paths);
            }
            return new ModFileIndex(rootList, pathsByName);
        }

        private const uint FileFlagBackupSemantics = 0x02000000;
        private const uint OpenExisting = 3;
        private const uint FileShareAll = 0x7;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle, char[] buffer, uint length, uint flags);

        /// <summary>リンクをすべて解決した実体のパス。調べられなければ null</summary>
        private static string RealPath(string path)
        {
            using (var handle = CreateFileW(path, 0, FileShareAll, IntPtr.Zero, OpenExisting, FileFlagBackupSemantics, IntPtr.Zero))
            {
                if (handle.IsInvalid)
                    return null;
                var buffer = new char[512];
                var length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Length, 0);
                if (length > buffer.Length)
                {
                    buffer = new char[length];
                    length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Length, 0);
                }
                if (length == 0 || length > buffer.Length)
                    return null;
                var real = new string(buffer, 0, (int)length);
                if (real.StartsWith(@"\\?\UNC\", StringComparison.Ordinal))
                    return @"\\" + real.Substring(8);
                if (real.StartsWith(@"\\?\", StringComparison.Ordinal))
                    return real.Substring(4);
                return real;
            }
        }
    }
}
