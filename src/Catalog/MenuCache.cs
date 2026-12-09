using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public sealed class MenuCacheEntry
    {
        public string Path;
        public long Size;
        /// <summary>更新日時 (UTC) の Ticks</summary>
        public long LastWriteTicks;
        /// <summary>一覧に出さない .menu (解析の失敗、additem 無し) は null。Path などの場所の値は持たない</summary>
        public MenuItem Item;
    }

    /// <summary>.menu の解析結果のキャッシュ。サイズか更新日時が違うファイルだけを解析し直すのに使う</summary>
    public static class MenuCache
    {
        private const string Magic = "CRC3D3.ModItemExplorer.MenuCache";
        public const int FormatVersion = 1;

        /// <summary>無い、版が違う、読めないときは空を返す。読めないときだけ warn に知らせる</summary>
        public static Dictionary<string, MenuCacheEntry> Read(string path, Action<string> warn)
        {
            var entries = new Dictionary<string, MenuCacheEntry>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path))
                return entries;
            try
            {
                using (var r = new BinaryReader(File.OpenRead(path), Encoding.UTF8))
                {
                    if (r.ReadString() != Magic || r.ReadInt32() != FormatVersion)
                        return entries;
                    var count = r.ReadInt32();
                    for (var i = 0; i < count; i++)
                    {
                        var entry = new MenuCacheEntry { Path = r.ReadString(), Size = r.ReadInt64(), LastWriteTicks = r.ReadInt64() };
                        if (r.ReadBoolean())
                        {
                            entry.Item = new MenuItem
                            {
                                Name = ReadNullable(r),
                                Category = ReadNullable(r),
                                Description = ReadNullable(r),
                                IconFile = ReadNullable(r),
                                ModelFile = ReadNullable(r),
                            };
                        }
                        entries[entry.Path] = entry;
                    }
                }
                return entries;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException)
            {
                warn($".menu のキャッシュを読めないので作り直します: {path} ({e.Message})");
                entries.Clear();
                return entries;
            }
        }

        /// <summary>path + ".tmp" に書いてから置き換える。途中で失敗しても前のキャッシュは壊さない</summary>
        public static void Write(string path, IReadOnlyCollection<MenuCacheEntry> entries)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            using (var w = new BinaryWriter(File.Create(tmp), Encoding.UTF8))
            {
                w.Write(Magic);
                w.Write(FormatVersion);
                w.Write(entries.Count);
                foreach (var entry in entries)
                {
                    w.Write(entry.Path);
                    w.Write(entry.Size);
                    w.Write(entry.LastWriteTicks);
                    w.Write(entry.Item != null);
                    if (entry.Item == null)
                        continue;
                    WriteNullable(w, entry.Item.Name);
                    WriteNullable(w, entry.Item.Category);
                    WriteNullable(w, entry.Item.Description);
                    WriteNullable(w, entry.Item.IconFile);
                    WriteNullable(w, entry.Item.ModelFile);
                }
            }
            if (File.Exists(path))
                File.Replace(tmp, path, null);
            else
                File.Move(tmp, path);
        }

        private static string ReadNullable(BinaryReader r) => r.ReadBoolean() ? r.ReadString() : null;

        private static void WriteNullable(BinaryWriter w, string s)
        {
            w.Write(s != null);
            if (s != null)
                w.Write(s);
        }
    }
}
