using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// アイテムの一覧の行に出すアイコン。描いた行の分だけを、1 フレームに決めた時間まで読み込む。
    /// 前の描画で描かなかった行のアイコンは捨てるので、持つ数は見えている行の数で頭打ちになる。メインスレッドだけで使う
    /// </summary>
    internal sealed class IconCache : IDisposable
    {
        /// <summary>配置のリークの数え上げ (MIE:) と分けて数えるための名前の接頭辞</summary>
        public const string NamePrefix = "MIE-icon:";
        private const long BudgetTicks = 4 * TimeSpan.TicksPerMillisecond;

        private readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _drawn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _unused = new List<string>();
        private readonly Stopwatch _budget = new Stopwatch();
        private ModFileIndex _index;
        private int _budgetFrame = -1;

        /// <summary>作って破棄していない Texture2D の数</summary>
        public int LiveCount => _icons.Count;

        /// <summary>行を描くときに呼ぶ。まだ読めていなければ null (時間が余れば次のフレームで読む)</summary>
        public Texture2D Get(MenuItem item, ModFileIndex index)
        {
            if (index != _index)
            {
                ReleaseAll();
                _failed.Clear();
                _index = index;
            }
            _drawn.Add(item.Path);
            if (_icons.TryGetValue(item.Path, out var icon))
                return icon;
            if (string.IsNullOrEmpty(item.IconFile) || _failed.Contains(item.Path) || !HasBudget())
                return null;
            _budget.Start();
            try
            {
                icon = Load(item, index);
            }
            finally
            {
                _budget.Stop();
            }
            if (icon == null)
                _failed.Add(item.Path);
            else
                _icons[item.Path] = icon;
            return icon;
        }

        /// <summary>Repaint の終わりに呼ぶ。この描画で描かなかった行のアイコンを捨てる</summary>
        public void EndRepaint()
        {
            _unused.Clear();
            foreach (var path in _icons.Keys)
            {
                if (!_drawn.Contains(path))
                    _unused.Add(path);
            }
            foreach (var path in _unused)
            {
                Object.Destroy(_icons[path]);
                _icons.Remove(path);
            }
            _drawn.Clear();
        }

        public void ReleaseAll()
        {
            foreach (var icon in _icons.Values)
                Object.Destroy(icon);
            _icons.Clear();
            _drawn.Clear();
        }

        public void Dispose() => ReleaseAll();

        private bool HasBudget()
        {
            if (_budgetFrame != Time.frameCount)
            {
                _budgetFrame = Time.frameCount;
                _budget.Reset();
            }
            return _budget.ElapsedTicks * TimeSpan.TicksPerSecond / Stopwatch.Frequency < BudgetTicks;
        }

        private static Texture2D Load(MenuItem item, ModFileIndex index)
        {
            var name = item.IconFile.EndsWith(".tex", StringComparison.OrdinalIgnoreCase) ? item.IconFile : item.IconFile + ".tex";
            var path = index.Resolve(name, Path.GetDirectoryName(item.Path));
            if (path == null)
                return null;
            byte[] data;
            try
            {
                data = File.ReadAllBytes(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
            var tex = TexParser.Parse(data);
            return tex.Ok ? TextureDecoder.Decode(tex.Value, NamePrefix + name, out _) : null;
        }
    }
}
