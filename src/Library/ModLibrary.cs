using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public enum LibraryState
    {
        Idle,
        Loading,
        Ready,
        Failed,
    }

    /// <summary>
    /// 今の索引と .menu の一覧とテクスチャを持つ。読み込みはワーカースレッドで行い、
    /// 結果の差し替えは Update (メインスレッド) で行う
    /// </summary>
    public sealed class ModLibrary : IDisposable
    {
        private readonly Func<IReadOnlyList<string>> _roots;
        private readonly string _cachePath;
        private readonly Action<string> _warn;
        private MenuCatalogLoader _loader;
        private Task<MenuCatalog> _task;
        private CancellationTokenSource _cancellation;

        public MenuCatalog Catalog { get; private set; } = MenuCatalog.Empty;
        public ModFileIndex Index => Catalog.Index;
        public TextureStore Textures { get; } = new TextureStore();
        public LibraryState State { get; private set; }
        /// <summary>State が Failed のときの理由</summary>
        public string Error { get; private set; }
        public int Processed => _loader?.Processed ?? 0;
        public int Total => _loader?.Total ?? 0;
        /// <summary>Catalog を差し替えたときにメインスレッドで呼ぶ</summary>
        public event Action CatalogChanged;

        /// <param name="roots">読み直すたびに呼んで、その時点の Mod フォルダーの一覧を得る</param>
        public ModLibrary(Func<IReadOnlyList<string>> roots, string cachePath, Action<string> warn)
        {
            _roots = roots;
            _cachePath = cachePath;
            _warn = warn;
        }

        /// <summary>Mod フォルダーを読み直す。読み込み中なら前の読み込みを捨てる</summary>
        public void Reload()
        {
            var roots = _roots();
            _cancellation?.Cancel();
            _cancellation = new CancellationTokenSource();
            _loader = new MenuCatalogLoader(_cachePath, _warn);
            _task = _loader.StartAsync(roots, _cancellation.Token);
            State = LibraryState.Loading;
            Error = null;
        }

        /// <summary>メインスレッドで毎フレーム呼ぶ</summary>
        public void Update()
        {
            if (_task == null || !_task.IsCompleted)
                return;
            var task = _task;
            _task = null;
            if (task.IsCanceled)
                return;
            if (task.IsFaulted)
            {
                State = LibraryState.Failed;
                Error = task.Exception.GetBaseException().Message;
                _warn($"Mod の一覧を作れませんでした: {Error}");
                return;
            }
            Catalog = task.Result;
            State = LibraryState.Ready;
            CatalogChanged?.Invoke();
        }

        public void Dispose()
        {
            _cancellation?.Cancel();
            _task = null;
            Textures.Dispose();
        }
    }
}
