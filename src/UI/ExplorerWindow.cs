using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>アイテム・配置・プリセット・設定の 4 つのタブを持つウィンドウ</summary>
    internal sealed partial class ExplorerWindow : DockableWindowBase, IDisposable
    {
        public const string Title = "ModItemExplorer";

        internal enum Tab
        {
            Items,
            Placements,
            Presets,
            Settings,
        }

        private const int WindowId = 0x4D494545;
        private const int DefaultWidth = 640;
        private const int DefaultHeight = 640;
        private const float RowHeight = 20f;
        private const float TabWidth = 90f;
        private static readonly string[] TabLabels = { "アイテム", "配置", "プリセット", "設定" };
        private static readonly Color ErrorColor = new Color(1f, 0.45f, 0.45f);
        private static readonly Color NoticeColor = new Color(1f, 0.9f, 0.4f);
        private static readonly Color SubColor = new Color(0.7f, 0.7f, 0.7f);

        private readonly PlacementManager _placements;
        private readonly ModLibrary _library;
        private readonly PresetStore _presets;
        private readonly PluginConfigStore _config;
        private readonly GizmoDriver _gizmo;
        private readonly GUIView _rootView = new GUIView();
        private readonly GUIView _contentView = new GUIView();
        private int _width = DefaultWidth;
        private int _height = DefaultHeight;
        private string _message;
        private bool _messageIsError;
        private MenuItem _pendingAdd;
        private bool _pendingAddPainted;

        internal Tab CurrentTab { get; private set; }
        /// <summary>「追加」の読み込み中の表示を最後に描いたフレーム</summary>
        internal int LastAddIndicatorFrame { get; private set; } = -1;
        /// <summary>最後の「追加」で読み込みを始めたフレームと、かかった時間</summary>
        internal int LastAddStartFrame { get; private set; } = -1;
        internal long LastAddMilliseconds { get; private set; }
        internal bool IsAddPending => _pendingAdd != null;
        internal string Message => _message;

        protected override int windowId => WindowId;
        protected override string windowTitle => Title;
        protected override int minWidth => 480;
        protected override int minHeight => 420;

        internal ExplorerWindow(PlacementManager placements, ModLibrary library, PresetStore presets, PluginConfigStore config, GizmoDriver gizmo)
        {
            _placements = placements;
            _library = library;
            _presets = presets;
            _config = config;
            _gizmo = gizmo;
            windowIndex = 0;
            InitItems();
            InitPlacements();
        }

        protected override void LoadPlacement(out int x, out int y, out int width, out int height)
        {
            x = -1;
            y = -1;
            width = DefaultWidth;
            height = DefaultHeight;
        }

        public override void Init()
        {
            base.Init();
            OnSizeChanged((int)localWindowRect.width, (int)localWindowRect.height);
        }

        protected override void OnSizeChanged(int width, int height)
        {
            _width = width;
            _height = height;
            _rootView.Init(0, 0, _width, _height);
            _contentView.Init(FRAME, HEADER_HEIGHT, _width - FRAME * 2, _height - HEADER_HEIGHT - FRAME);
            _contentView.parent = _rootView;
        }

        public override void Update()
        {
            base.Update();
            if (_pendingAdd != null && _pendingAddPainted)
                AddPending();
            UpdateSearch();
            var mousePressed = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
            if (_edit.ShouldCommit(Input.GetMouseButton(0), mousePressed, GUIUtility.keyboardControl, _placements.SelectedId))
                CommitEdit();
        }

        public override void Close()
        {
            CommitEdit();
            _pendingAdd = null;
            _confirmDelete = null;
            _icons.ReleaseAll();
            base.Close();
        }

        public void Dispose()
        {
            _icons.Dispose();
        }

        /// <summary>
        /// 一覧の行を押したときに呼ぶ。読み込みはメインスレッドを止めるので、読み込み中の表示を 1 度描いてから
        /// 次のフレームで SpawnPoint.Default() に置き、置いたものを選ぶ
        /// </summary>
        internal void RequestAdd(MenuItem item)
        {
            if (_pendingAdd != null)
                return;
            _pendingAdd = item;
            _pendingAddPainted = false;
            _message = null;
        }

        protected override void DrawContent()
        {
            _rootView.ResetLayout();
            var view = _contentView;
            view.ResetLayout();
            var enabled = _pendingAdd == null && !ComboBoxPopupWindow.instance.IsOpenFor(this);
            view.SetEnabled(enabled);

            var tab = (Tab)view.DrawTabs((IList<string>)TabLabels, (int)CurrentTab, TabWidth, RowHeight);
            if (tab != CurrentTab)
                SwitchTab(tab);
            DrawStatus(view);
            view.DrawHorizontalLine(Color.gray);

            switch (CurrentTab)
            {
                case Tab.Items:
                    DrawItems(view, enabled);
                    break;
                case Tab.Placements:
                    DrawPlacements(view, enabled);
                    break;
                case Tab.Presets:
                    DrawPresets(view, enabled);
                    break;
                case Tab.Settings:
                    DrawSettings(view, enabled);
                    break;
            }

            ComboBoxPopupWindow.instance.ProcessFocus(_rootView, this);
            if (Event.current.type == EventType.Repaint)
            {
                _icons.EndRepaint();
                if (_pendingAdd != null)
                {
                    _pendingAddPainted = true;
                    LastAddIndicatorFrame = Time.frameCount;
                }
            }
        }

        public override void OnLoad()
        {
            base.OnLoad();
            RefreshPresetNames();
        }

        internal void SwitchTab(Tab tab)
        {
            CommitEdit();
            CurrentTab = tab;
            _confirmDelete = null;
            if (tab == Tab.Presets)
                RefreshPresetNames();
        }

        private void DrawStatus(GUIView view)
        {
            switch (_library.State)
            {
                case LibraryState.Loading:
                    view.DrawLabel($"Mod の一覧を読み込み中です: {_library.Processed:N0} / {_library.Total:N0}", -1, RowHeight, NoticeColor);
                    break;
                case LibraryState.Failed:
                    view.DrawLabel($"Mod の一覧を作れませんでした: {_library.Error}", -1, RowHeight, ErrorColor);
                    break;
                default:
                    view.DrawLabel($"Mod のアイテム {_library.Catalog.Items.Count:N0} 件、配置 {_placements.Placements.Count} 体", -1, RowHeight);
                    break;
            }
            if (_pendingAdd != null)
                view.DrawLabel($"読み込み中です: {DisplayName(_pendingAdd)}", -1, RowHeight, NoticeColor);
            else if (_message != null)
                view.DrawLabel(_message, -1, RowHeight, _messageIsError ? ErrorColor : SubColor);
        }

        private void AddPending()
        {
            var item = _pendingAdd;
            _pendingAdd = null;
            LastAddStartFrame = Time.frameCount;
            var watch = Stopwatch.StartNew();
            var placed = _placements.Add(item.Path, DisplayName(item), SpawnPoint.Default(), Quaternion.identity, out var error);
            LastAddMilliseconds = watch.ElapsedMilliseconds;
            if (placed == null)
            {
                ShowError($"追加できませんでした: {error}");
                return;
            }
            _placements.Select(placed.Id);
            ShowMessage($"追加しました: {placed.DisplayName} ({LastAddMilliseconds} ms)");
        }

        private void ShowMessage(string message)
        {
            _message = message;
            _messageIsError = false;
        }

        private void ShowError(string message)
        {
            _message = message;
            _messageIsError = true;
            Plugin.Log.LogWarning(message);
        }

        private static string DisplayName(MenuItem item)
        {
            return string.IsNullOrEmpty(item.Name) ? Path.GetFileNameWithoutExtension(item.FileName) : item.Name;
        }

        /// <summary>ビューの今の位置から、残りの高さを height だけ取って進める</summary>
        private static Rect TakeRect(GUIView view, float height)
        {
            var rect = view.GetDrawRect(-1, height);
            view.NextElement(rect);
            return rect;
        }

        private static void InitPanel(GUIView panel, GUIView parent, Rect rect, bool enabled)
        {
            panel.Init(rect);
            panel.parent = parent;
            panel.padding = Vector2.zero;
            panel.SetEnabled(enabled);
        }
    }
}
