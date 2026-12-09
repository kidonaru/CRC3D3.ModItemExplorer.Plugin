using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>フォルダーのツリーの 1 節。ルートごとに 1 本の木になる</summary>
    public sealed class MenuFolder
    {
        internal readonly List<MenuFolder> children = new List<MenuFolder>();
        internal readonly List<MenuItem> items = new List<MenuItem>();

        /// <summary>カタログの中で一意</summary>
        public int Id { get; internal set; }
        /// <summary>ルートはルートのフルパス、それ以外はフォルダー名</summary>
        public string Name { get; internal set; }
        public int RootIndex { get; internal set; }
        /// <summary>ルートからの相対フォルダー。ルートは空文字</summary>
        public string Folder { get; internal set; }
        public IReadOnlyList<MenuFolder> Children => children;
        /// <summary>直下のアイテム</summary>
        public IReadOnlyList<MenuItem> Items => items;
        /// <summary>子孫を含むアイテムの数</summary>
        public int TotalCount { get; internal set; }
    }

    /// <summary>.menu の一覧。作った後は変更しないので、ワーカースレッドで作ってメインスレッドで参照を差し替える</summary>
    public sealed class MenuCatalog
    {
        public static readonly MenuCatalog Empty = new MenuCatalog(
            new ModFileIndex(new string[0], new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)),
            new MenuItem[0]);

        /// <summary>この一覧を作った索引。モデルやテクスチャの解決にも使う</summary>
        public ModFileIndex Index { get; }
        /// <summary>ルート、フォルダー、ファイル名の順に並ぶ</summary>
        public IReadOnlyList<MenuItem> Items { get; }
        /// <summary>Index.Roots と同じ順</summary>
        public IReadOnlyList<MenuFolder> Roots { get; }

        public MenuCatalog(ModFileIndex index, IEnumerable<MenuItem> items)
        {
            Index = index;
            var sorted = new List<MenuItem>(items);
            sorted.Sort(CompareItems);
            Items = sorted;
            Roots = BuildTree(index.Roots, sorted);
        }

        /// <summary>
        /// 名前かファイル名に pattern を含むアイテムを返す。* と ? をワイルドカードとして使え、大文字小文字は区別しない。
        /// scope を渡せばそのフォルダーの子孫に絞る。pattern が空なら絞り込まない
        /// </summary>
        public List<MenuItem> Search(string pattern, MenuFolder scope = null)
        {
            var regex = string.IsNullOrEmpty(pattern) ? null : WildcardToRegex(pattern);
            var result = new List<MenuItem>();
            foreach (var item in Items)
            {
                if (scope != null && !IsInFolder(item, scope))
                    continue;
                if (regex == null || regex.IsMatch(item.Name ?? "") || regex.IsMatch(item.FileName))
                    result.Add(item);
            }
            return result;
        }

        private static Regex WildcardToRegex(string pattern)
        {
            var escaped = Regex.Escape(pattern).Replace(@"\*", ".*").Replace(@"\?", ".");
            return new Regex(escaped, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private static bool IsInFolder(MenuItem item, MenuFolder folder)
        {
            if (item.RootIndex != folder.RootIndex)
                return false;
            if (folder.Folder.Length == 0)
                return true;
            return item.Folder.StartsWith(folder.Folder, StringComparison.OrdinalIgnoreCase)
                && (item.Folder.Length == folder.Folder.Length || item.Folder[folder.Folder.Length] == '\\');
        }

        private static int CompareItems(MenuItem a, MenuItem b)
        {
            var c = a.RootIndex.CompareTo(b.RootIndex);
            if (c == 0)
                c = StringComparer.OrdinalIgnoreCase.Compare(a.Folder, b.Folder);
            if (c == 0)
                c = StringComparer.OrdinalIgnoreCase.Compare(a.FileName, b.FileName);
            return c;
        }

        private static List<MenuFolder> BuildTree(IReadOnlyList<string> roots, List<MenuItem> sortedItems)
        {
            var nextId = 0;
            var result = new List<MenuFolder>();
            var byKey = new Dictionary<string, MenuFolder>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < roots.Count; i++)
            {
                var root = new MenuFolder { Id = nextId++, Name = roots[i], RootIndex = i, Folder = "" };
                result.Add(root);
                byKey[i + "|"] = root;
            }
            foreach (var item in sortedItems)
            {
                var node = result[item.RootIndex];
                node.TotalCount++;
                if (item.Folder.Length > 0)
                {
                    var start = 0;
                    while (start <= item.Folder.Length)
                    {
                        var end = item.Folder.IndexOf('\\', start);
                        if (end < 0)
                            end = item.Folder.Length;
                        var folder = item.Folder.Substring(0, end);
                        var key = item.RootIndex + "|" + folder;
                        if (!byKey.TryGetValue(key, out var child))
                        {
                            child = new MenuFolder { Id = nextId++, Name = item.Folder.Substring(start, end - start), RootIndex = item.RootIndex, Folder = folder };
                            byKey[key] = child;
                            node.children.Add(child);
                        }
                        node = child;
                        node.TotalCount++;
                        start = end + 1;
                    }
                }
                node.items.Add(item);
            }
            foreach (var root in result)
                SortChildren(root);
            return result;
        }

        private static void SortChildren(MenuFolder folder)
        {
            folder.children.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
            foreach (var child in folder.children)
                SortChildren(child);
        }
    }
}
