using System;
using System.Collections.Generic;
using System.IO;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>TextureStore から借りた 1 枚。返すときは TextureStore.Release に渡す</summary>
    public sealed class TextureLease
    {
        internal readonly TextureStore.Entry entry;
        internal bool released;

        internal TextureLease(TextureStore.Entry entry)
        {
            this.entry = entry;
        }

        public Texture2D Texture => entry.texture;
    }

    /// <summary>
    /// .tex を解決したパスと繰り返しの設定の組ごとに 1 枚だけ作り、参照数を数えて共有する。
    /// Mod に無い名前は CRC のアセットカタログから借りる。メインスレッドだけで使う
    /// </summary>
    public sealed class TextureStore : IDisposable
    {
        internal sealed class Entry
        {
            public string key;
            public Texture2D texture;
            public bool borrowed;
            public int refCount;
        }

        private const string CrcKeyPrefix = "crc:";

        /// <summary>COM3D2 の名前と、CRC のカタログでの名前が違うもの</summary>
        private static readonly Dictionary<string, string> CrcAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "toondress_shadow.tex", "toondressa_shadow.tex" },
        };

        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public int LiveOwnedCount { get; private set; }
        public int LiveBorrowedCount { get; private set; }

        /// <param name="texName">拡張子 .tex を含むファイル名</param>
        /// <param name="nearDirectory">参照元のフォルダー。同名の候補が複数あるときに近いものを選ぶ</param>
        /// <param name="wrapMode">Mod から読むテクスチャに付ける。CRC から借りたものは変えない</param>
        /// <returns>テクスチャ無しを指す名前か、見つからないか読めなければ null</returns>
        public TextureLease Acquire(ModFileIndex index, string texName, string nearDirectory, TextureWrapMode wrapMode)
        {
            if (string.IsNullOrEmpty(texName) || string.Equals(texName, "notex.tex", StringComparison.OrdinalIgnoreCase))
                return null;

            var path = index.Resolve(texName, nearDirectory);
            var key = path != null ? path + "|" + wrapMode : CrcKeyPrefix + CrcName(texName);
            if (!_entries.TryGetValue(key, out var entry))
            {
                entry = path != null ? LoadOwned(key, path, texName, wrapMode) : Borrow(key, texName);
                if (entry == null)
                    return null;
                _entries.Add(key, entry);
            }
            entry.refCount++;
            return new TextureLease(entry);
        }

        /// <summary>同じ lease を 2 度渡しても 1 度だけ返す。null は無視する</summary>
        public void Release(TextureLease lease)
        {
            if (lease == null || lease.released)
                return;
            lease.released = true;
            var entry = lease.entry;
            if (--entry.refCount > 0)
                return;
            if (_entries.TryGetValue(entry.key, out var current) && current == entry)
                _entries.Remove(entry.key);
            Free(entry);
        }

        /// <summary>
        /// lease のテクスチャを共有から外す。借りている側はそのまま使え、返したときに破棄される。
        /// 次に同じパスを Acquire するとファイルから読み直す。CRC から借りたテクスチャは外さない
        /// </summary>
        public void Detach(TextureLease lease)
        {
            var entry = lease.entry;
            if (lease.released || entry.borrowed)
                return;
            if (_entries.TryGetValue(entry.key, out var current) && current == entry)
                _entries.Remove(entry.key);
        }

        public void Dispose()
        {
            foreach (var entry in _entries.Values)
                Free(entry);
            _entries.Clear();
        }

        private Entry LoadOwned(string key, string path, string texName, TextureWrapMode wrapMode)
        {
            byte[] data;
            try
            {
                data = File.ReadAllBytes(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                WarnOnce(texName, $"テクスチャを読めませんでした: {path} ({e.Message})");
                return null;
            }
            var parsed = TexParser.Parse(data);
            if (!parsed.Ok)
            {
                WarnOnce(texName, $"テクスチャを解析できませんでした: {path} ({parsed.Error})");
                return null;
            }
            var texture = TextureDecoder.Decode(parsed.Value, ObjectNames.Model + Path.GetFileNameWithoutExtension(path), out var error);
            if (texture == null)
            {
                WarnOnce(texName, $"テクスチャを作れませんでした: {path} ({error})");
                return null;
            }
            texture.wrapMode = wrapMode;
            LiveOwnedCount++;
            return new Entry { key = key, texture = texture };
        }

        private Entry Borrow(string key, string texName)
        {
            var crcName = CrcName(texName);
            Texture2D texture = null;
            if (GameResource.ExistsFile(crcName))
                texture = GameResource.LoadAsset<Texture2D>(crcName);
            if (texture == null)
            {
                WarnOnce(texName, $"テクスチャが Mod フォルダーにも CRC にもありません: {texName}");
                return null;
            }
            LiveBorrowedCount++;
            return new Entry { key = key, texture = texture, borrowed = true };
        }

        private void Free(Entry entry)
        {
            if (entry.borrowed)
            {
                GameResource.Release(entry.texture);
                LiveBorrowedCount--;
            }
            else
            {
                UnityEngine.Object.Destroy(entry.texture);
                LiveOwnedCount--;
            }
        }

        private static string CrcName(string texName)
        {
            return CrcAliases.TryGetValue(texName, out var alias) ? alias : texName;
        }

        private void WarnOnce(string texName, string message)
        {
            if (_warned.Add(texName))
                MTEUtils.LogWarning("{0}", message);
        }
    }
}
