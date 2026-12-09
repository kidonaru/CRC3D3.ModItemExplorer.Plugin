using System;
using System.Collections.Generic;
using System.IO;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>ファイル名から Mod フォルダーの中のパスを引く。構築後は変更しないので、スレッド間で共有してよい</summary>
    public sealed class ModFileIndex
    {
        private static readonly string[] NoPaths = new string[0];

        private readonly Dictionary<string, string[]> _pathsByName;

        public IReadOnlyList<string> Roots { get; }

        /// <param name="pathsByName">キーはファイル名。値は大文字小文字を無視した順に並べたパス</param>
        internal ModFileIndex(IReadOnlyList<string> roots, Dictionary<string, string[]> pathsByName)
        {
            Roots = roots;
            _pathsByName = pathsByName;
        }

        public int FileCount
        {
            get
            {
                var count = 0;
                foreach (var paths in _pathsByName.Values)
                    count += paths.Length;
                return count;
            }
        }

        public int NameCount => _pathsByName.Count;

        /// <summary>
        /// 同名の候補から、nearDirectory とディレクトリのパスがフォルダー名の単位で先頭から最も長く一致するものを返す。
        /// 同じ長さなら、一致した先が浅いもの (同じフォルダーにあるものなど)、それも同じなら並べた順で先のもの。無ければ null
        /// </summary>
        public string Resolve(string fileName, string nearDirectory)
        {
            if (fileName == null || !_pathsByName.TryGetValue(fileName, out var paths))
                return null;
            if (paths.Length == 1 || nearDirectory == null)
                return paths[0];
            var best = paths[0];
            var bestLength = -1;
            var bestRest = int.MaxValue;
            foreach (var path in paths)
            {
                var directory = Path.GetDirectoryName(path);
                var length = CommonPrefixLength(directory, nearDirectory);
                var rest = 0;
                for (var i = length; i < directory.Length; i++)
                {
                    if (directory[i] == Path.DirectorySeparatorChar)
                        rest++;
                }
                if (length > bestLength || (length == bestLength && rest < bestRest))
                {
                    bestLength = length;
                    bestRest = rest;
                    best = path;
                }
            }
            return best;
        }

        public IReadOnlyList<string> PathsOf(string fileName)
        {
            return fileName != null && _pathsByName.TryGetValue(fileName, out var paths) ? paths : NoPaths;
        }

        /// <param name="extension">".menu" のように点を含める。大文字小文字は区別しない</param>
        public IEnumerable<string> FilesWithExtension(string extension)
        {
            foreach (var pair in _pathsByName)
            {
                if (!pair.Key.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                    continue;
                foreach (var path in pair.Value)
                    yield return path;
            }
        }

        /// <summary>フォルダー名の単位で一致する先頭の長さ。"Mod\dress1" と "Mod\dress10" は "Mod\" までしか一致しない</summary>
        private static int CommonPrefixLength(string a, string b)
        {
            var n = Math.Min(a.Length, b.Length);
            var i = 0;
            var segmentEnd = 0;
            while (i < n && char.ToLowerInvariant(a[i]) == char.ToLowerInvariant(b[i]))
            {
                if (a[i] == Path.DirectorySeparatorChar)
                    segmentEnd = i;
                i++;
            }
            var aEnds = i == a.Length || a[i] == Path.DirectorySeparatorChar;
            var bEnds = i == b.Length || b[i] == Path.DirectorySeparatorChar;
            return aEnds && bEnds ? i : segmentEnd;
        }
    }
}
