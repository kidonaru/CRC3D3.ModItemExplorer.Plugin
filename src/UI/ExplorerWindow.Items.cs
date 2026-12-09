using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed partial class ExplorerWindow
    {
        private const float SearchDelay = 0.3f;
        private const float TreeWidth = 200f;
        private const float PanelGap = 4f;
        private const float ItemRowHeight = 44f;
        private const float IconSize = 40f;
        private const float ScrollBarWidth = 16f;

        private readonly GUITreeView<MenuFolder> _tree = new GUITreeView<MenuFolder>();
        private readonly GUIView _treePanel = new GUIView();
        private readonly GUIView _itemPanel = new GUIView();
        private readonly IconCache _icons = new IconCache();
        private MenuCatalog _shownCatalog;
        private MenuFolder _folder;
        private string _searchText = "";
        private string _appliedSearch = "";
        private float _searchDue = -1f;
        private List<MenuItem> _items = new List<MenuItem>();
        private GUIStyle _subLabelStyle;

        /// <summary>今の絞り込みで一覧に並んでいるアイテム</summary>
        internal IReadOnlyList<MenuItem> ShownItems => _items;
        internal int LiveIconCount => _icons.LiveCount;

        private void InitItems()
        {
            _tree.getId = folder => folder.Id;
            _tree.getName = folder => folder.Name;
            _tree.isAlive = folder => true;
            _tree.getChildCount = folder => folder.Children.Count;
            _tree.getChild = (folder, index) => folder.Children[index];
            _tree.getLabel = folder => $"{folder.Name} ({folder.TotalCount:N0})";
            _tree.getLabelColor = folder => folder == _folder ? GUIView.option.accentColor : Color.white;
            _tree.isSelected = folder => folder == _folder;
            _tree.onSelected = SelectFolder;
        }

        /// <summary>検索欄に打った文字を、打ち終わってから一覧に反映する</summary>
        internal void SetSearch(string text, bool immediately)
        {
            _searchText = text ?? "";
            _searchDue = immediately ? 0f : Time.unscaledTime + SearchDelay;
        }

        private void UpdateSearch()
        {
            if (_searchDue < 0f || Time.unscaledTime < _searchDue)
                return;
            _searchDue = -1f;
            if (_appliedSearch == _searchText)
                return;
            _appliedSearch = _searchText;
            RefreshItems();
        }

        private void SelectFolder(MenuFolder folder)
        {
            _folder = folder;
            RefreshItems();
        }

        private void SyncCatalog()
        {
            var catalog = _library.Catalog;
            if (catalog == _shownCatalog)
                return;
            _shownCatalog = catalog;
            _folder = null;
            _tree.SetRoots(new List<MenuFolder>(catalog.Roots));
            _tree.Clear();
            foreach (var root in catalog.Roots)
                _tree.Expand(root.Id);
            RefreshItems();
        }

        private void RefreshItems()
        {
            _items = (_shownCatalog ?? _library.Catalog).Search(_appliedSearch, _folder);
            _itemPanel.scrollPosition = Vector2.zero;
        }

        private void DrawItems(GUIView view, bool enabled)
        {
            SyncCatalog();

            view.BeginHorizontal();
            if (view.DrawButton("一覧を読み直す", 110, RowHeight, enabled && _library.State != LibraryState.Loading))
                _library.Reload();
            view.DrawLabel("検索", 36, RowHeight);
            view.DrawTextField(_searchText, -1, RowHeight, text => SetSearch(text, false));
            view.EndLayout();

            view.BeginHorizontal();
            if (view.DrawButton("すべて", 60, RowHeight, enabled && _folder != null))
                SelectFolder(null);
            var scope = _folder == null ? "すべてのフォルダー" : _folder.Folder.Length == 0 ? _folder.Name : _folder.Folder;
            view.DrawLabel($"{scope}: {_items.Count:N0} 件 (押すと置きます)", -1, RowHeight);
            view.EndLayout();

            var area = view.GetDrawRect(-1, -1);
            view.NextElement(area);
            var treeWidth = Mathf.Min(TreeWidth, area.width * 0.4f);
            InitPanel(_treePanel, view, new Rect(area.x, area.y, treeWidth, area.height), enabled);
            _tree.Draw(_treePanel, new Rect(0f, 0f, treeWidth, area.height));
            InitPanel(_itemPanel, view, new Rect(area.x + treeWidth + PanelGap, area.y, area.width - treeWidth - PanelGap, area.height), enabled);
            DrawItemList(_itemPanel);
        }

        /// <summary>見えている行だけを描く。3 万件を超える一覧でも描画とアイコンの読み込みは見えている数で済む</summary>
        private void DrawItemList(GUIView panel)
        {
            var width = panel.viewRect.width;
            var height = panel.viewRect.height;
            var contentWidth = Mathf.Max(width - ScrollBarWidth, 0f);
            panel.BeginScrollView(width, height, new Rect(0f, 0f, contentWidth, _items.Count * ItemRowHeight), false, true);
            var first = Mathf.Max(0, (int)(panel.scrollPosition.y / ItemRowHeight));
            var last = Mathf.Min(_items.Count - 1, (int)((panel.scrollPosition.y + height) / ItemRowHeight));
            for (var i = first; i <= last; i++)
                DrawItemRow(_items[i], new Rect(0f, i * ItemRowHeight, contentWidth, ItemRowHeight - 2f));
            panel.currentPos.y = _items.Count * ItemRowHeight;
            panel.EndScrollView(0f);
        }

        private void DrawItemRow(MenuItem item, Rect rect)
        {
            if (GUI.Button(rect, GUIContent.none, GUIView.gsButton))
                RequestAdd(item);
            var icon = _icons.Get(item, _shownCatalog.Index);
            if (icon != null)
                GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 1f, IconSize, IconSize), icon, ScaleMode.ScaleToFit);
            var x = rect.x + IconSize + 8f;
            var labelWidth = rect.width - x - 4f;
            GUI.Label(new Rect(x, rect.y + 2f, labelWidth, 20f), DisplayName(item), GUIView.gsLabel);
            GUI.Label(new Rect(x, rect.y + 21f, labelWidth, 20f), item.FileName, SubLabelStyle);
        }

        private GUIStyle SubLabelStyle
        {
            get
            {
                if (_subLabelStyle == null)
                {
                    _subLabelStyle = new GUIStyle(GUIView.gsLabel) { fontSize = 11 };
                    _subLabelStyle.normal.textColor = SubColor;
                }
                return _subLabelStyle;
            }
        }
    }
}
