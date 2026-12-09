using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>索引の .menu を全部解析して MenuCatalog を作る。進み具合はどのスレッドからでも読める</summary>
    public sealed class MenuCatalogLoader
    {
        private readonly string _cachePath;
        private readonly Action<string> _warn;
        private int _processed;
        private int _total;

        public int Processed => Volatile.Read(ref _processed);
        public int Total => Volatile.Read(ref _total);

        /// <param name="cachePath">null ならキャッシュを使わない</param>
        public MenuCatalogLoader(string cachePath, Action<string> warn)
        {
            _cachePath = cachePath;
            _warn = warn;
        }

        /// <summary>ワーカースレッドで索引を作ってから一覧を作る</summary>
        public Task<MenuCatalog> StartAsync(IReadOnlyList<string> roots, CancellationToken cancellation = default)
        {
            return Task.Run(() => Load(ModFileIndexBuilder.Build(roots, _warn), cancellation), cancellation);
        }

        /// <summary>呼んだスレッドで最後まで実行する。メインスレッドでは呼ばない</summary>
        public MenuCatalog Load(ModFileIndex index, CancellationToken cancellation = default)
        {
            var cached = _cachePath != null
                ? MenuCache.Read(_cachePath, _warn)
                : new Dictionary<string, MenuCacheEntry>();
            var paths = new List<string>(index.FilesWithExtension(".menu"));
            Volatile.Write(ref _processed, 0);
            Volatile.Write(ref _total, paths.Count);

            var entries = new List<MenuCacheEntry>(paths.Count);
            var changed = cached.Count != paths.Count;
            foreach (var path in paths)
            {
                cancellation.ThrowIfCancellationRequested();
                var entry = ReuseOrParse(path, cached, ref changed);
                if (entry != null)
                    entries.Add(entry);
                Interlocked.Increment(ref _processed);
            }

            if (changed && _cachePath != null)
            {
                try
                {
                    MenuCache.Write(_cachePath, entries);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    _warn($".menu のキャッシュを書けませんでした: {_cachePath} ({e.Message})");
                }
            }

            var items = new List<MenuItem>();
            foreach (var entry in entries)
            {
                if (entry.Item == null)
                    continue;
                PlaceItem(entry.Item, entry.Path, index.Roots);
                items.Add(entry.Item);
            }
            return new MenuCatalog(index, items);
        }

        private MenuCacheEntry ReuseOrParse(string path, Dictionary<string, MenuCacheEntry> cached, ref bool changed)
        {
            byte[] data;
            long size;
            long ticks;
            try
            {
                var info = new FileInfo(path);
                size = info.Length;
                ticks = info.LastWriteTimeUtc.Ticks;
                if (cached.TryGetValue(path, out var hit) && hit.Size == size && hit.LastWriteTicks == ticks)
                    return hit;
                data = File.ReadAllBytes(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _warn($".menu を読めませんでした: {path} ({e.Message})");
                return null;
            }

            changed = true;
            var entry = new MenuCacheEntry { Path = path, Size = size, LastWriteTicks = ticks };
            var result = MenuParser.Parse(data);
            if (!result.Ok)
            {
                _warn($".menu を解析できませんでした: {path} ({result.Error})");
                return entry;
            }
            var menu = result.Value;
            if (menu.AddItems.Count == 0)
                return entry;
            entry.Item = new MenuItem
            {
                Name = menu.Name,
                Category = menu.Category,
                Description = menu.Description,
                IconFile = menu.IconFile,
                ModelFile = menu.AddItems[0].ModelFile,
            };
            return entry;
        }

        /// <summary>ルートの設定で変わる値は、キャッシュに入れずに毎回決める</summary>
        private static void PlaceItem(MenuItem item, string path, IReadOnlyList<string> roots)
        {
            item.Path = path;
            item.FileName = Path.GetFileName(path);
            var directory = Path.GetDirectoryName(path);
            for (var i = 0; i < roots.Count; i++)
            {
                var root = roots[i];
                if (!directory.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (directory.Length == root.Length)
                {
                    item.RootIndex = i;
                    item.Folder = "";
                    return;
                }
                if (directory[root.Length] == Path.DirectorySeparatorChar || root.EndsWith(Path.DirectorySeparatorChar.ToString()))
                {
                    item.RootIndex = i;
                    item.Folder = directory.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar);
                    return;
                }
            }
            item.RootIndex = 0;
            item.Folder = "";
        }
    }
}
