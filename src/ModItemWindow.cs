using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public enum ContentMode
    {
        モデル,
        設定,
    }

    public class ModItemWindow : DockableWindowBase
    {
        public readonly static int WINDOW_ID = 582870;
        public readonly static int VARIATION_WINDOW_ID = 4474065;
        public readonly static int MIN_WINDOW_WIDTH = 600;
        public readonly static int DRAG_EDGE_WIDTH = 5;
        public readonly static int MIN_WINDOW_HEIGHT = 320;
        public readonly static int INFO_HEIGHT = (20 + 5) * 3 + 10;
        public readonly static int MIN_NAVI_WIDTH = 100;
        public readonly static int MAX_NAVI_WIDTH = 400;
        public readonly static int VARIATION_WIDTH = 100;
        public readonly static int FOOTER_HEIGHT = 20;

        private static ModItemExplorer plugin => ModItemExplorer.instance;
        private static TextureManager textureManager => TextureManager.instance;
        private static ModItemManager modItemManager => ModItemManager.instance;
        private static WindowManager windowManager => WindowManager.instance;
        private static ModelPlacerManager modelPlacerManager => ModelPlacerManager.instance;
        private static ConfigManager configManager => ConfigManager.instance;
        private static ItemHistoryManager itemHistoryManager => ItemHistoryManager.instance;
        private static Config config => ConfigManager.instance.config;
        private static DirItem rootItem => modItemManager.rootItem;

        protected override int windowId => WINDOW_ID;
        protected override string windowTitle => PluginInfo.WindowName;
        protected override int minWidth => MIN_WINDOW_WIDTH;
        protected override int minHeight => MIN_WINDOW_HEIGHT;

        private Rect _variationWindowRect;

        private readonly UIScaleSliderRow _uiScaleRow = new UIScaleSliderRow();

        private int _windowWidth = 960;
        private int _windowHeight = 480;
        private int _naviWidth = 200;
        private bool _initializedGUI = false;

        private ModItemBase _selectedItem = null;
        private ModItemBase selectedItem
        {
            get => _selectedItem;
            set
            {
                if (_selectedItem == value)
                {
                    return;
                }

                if (selectedMenuItem != null)
                {
                    selectedMenuItem.scrollPosition = _variationView.scrollPosition;
                }

                _selectedItem = value;

                if (selectedMenuItem != null)
                {
                    _variationView.scrollPosition = selectedMenuItem.scrollPosition;
                }
            }
        }

        private readonly static float SEARCH_DEBOUNCE_SECONDS = 0.5f;

        private readonly static float SEARCH_FOCUS_RESTORE_TIMEOUT = 1f;

        // IMGUI のコントロール名は Unity 全体で共有されるため、他プラグインと衝突しないよう修飾する
        private readonly static string SEARCH_FIELD_CONTROL_NAME =
            "COM3D2.ModItemExplorer.SearchField";

        private float _searchScheduledTime = -1f;

        private enum SearchFocusRestoreStep
        {
            None,
            RequestFocus,
            MoveCaretToEnd,
        }

        private SearchFocusRestoreStep _searchFocusRestoreStep = SearchFocusRestoreStep.None;

        private float _searchFocusRestoreLimitTime = 0f;

        private MenuInfo _mouseOverMenu = null;
        private ModItemBase _mouseOverItem = null;
        private int _mouseOverFrameCount = 0;
        private ModItemBase _focusedItem = null;

        private GUIView _rootView = new GUIView();
        private GUIView _infoView = new GUIView();
        private GUIView _naviView = new GUIView();
        private GUIView _contentView = new GUIView();
        private GUIView _contentSettingView = new GUIView();
        private GUIView _footerView = new GUIView();

        private GUIView _variationView = new GUIView();

        public GUIStyle gsWin => GUIView.gsWin;

        // 組み込みスタイルの複製は OnGUI 内でしかできないため遅延生成する
        private GUIStyle _gsHiddenButton = null;
        private GUIStyle gsHiddenButton
        {
            get
            {
                if (_gsHiddenButton == null)
                {
                    _gsHiddenButton = new GUIStyle("button")
                    {
                        fontSize = 12,
                        alignment = TextAnchor.MiddleCenter,
                    };
                }
                return _gsHiddenButton;
            }
        }

        private MenuItem selectedMenuItem => selectedItem as MenuItem;

        private bool canCreateSelectedModel
            => selectedItem is MenuItem || selectedItem is BgObjectItem || selectedItem is ModelTemplateItem;

        public bool isModelMode => _contentMode == ContentMode.モデル;

        private bool isVariationVisible
        {
            get
            {
                if (selectedMenuItem == null)
                {
                    return false;
                }

                return true;
            }
        }

        public ModItemWindow()
        {
            this.windowIndex = 0;
        }

        protected override void LoadPlacement(out int x, out int y, out int width, out int height)
        {
            x = config.windowPosX;
            y = config.windowPosY;
            width = config.windowWidth;
            height = config.windowHeight;
        }

        protected override void StorePlacement(int x, int y, int width, int height)
        {
            config.windowPosX = x;
            config.windowPosY = y;
            config.windowWidth = width;
            config.windowHeight = height;
            config.dirty = true;
        }

        private int _infoHeight = INFO_HEIGHT;

        protected override void OnSizeChanged(int width, int height)
        {
            _windowWidth = width;
            _windowHeight = height;
            InitView();
        }

        public void InitView()
        {
            var headerHeight = DockableWindowBase.HEADER_HEIGHT;

            _rootView.Init(0, 0, _windowWidth, _windowHeight);
            var infoHeight = _infoHeight;
            _infoView.Init(0, headerHeight, _windowWidth, infoHeight);

            var contentHeight = _windowHeight - headerHeight - infoHeight - FOOTER_HEIGHT;
            _naviView.Init(0, headerHeight + infoHeight, _naviWidth, contentHeight);
            _contentView.Init(_naviWidth, headerHeight + infoHeight, _windowWidth - _naviWidth - DRAG_EDGE_WIDTH, contentHeight);
            _contentSettingView.Init(_naviWidth, headerHeight + infoHeight, _windowWidth - _naviWidth, contentHeight);
            _footerView.Init(0, _windowHeight - FOOTER_HEIGHT, _windowWidth, FOOTER_HEIGHT);

            _variationView.Init(0, 0, VARIATION_WIDTH, _windowHeight);

            _infoView.parent = _rootView;
            _naviView.parent = _rootView;
            _contentView.parent = _rootView;
            _contentSettingView.parent = _rootView;
            _footerView.parent = _rootView;
        }

        public override void Init()
        {
            base.Init();

            _windowWidth = (int)localWindowRect.width;
            _windowHeight = (int)localWindowRect.height;
            InitView();

            _categoryComboBox.onSelected = (item, _) => SetCurrentDirItem(item);
            _tagFilterComboBox.onSelected = (tag, _) =>
            {
                _tagFilter.selectedTag = tag;
                _contentView.scrollPosition = Vector2.zero;
            };
        }

        public override void Close()
        {
            base.Close();
            _uiScaleRow.Discard();

            plugin.isEnable = false;
        }

        protected override void OnTabVisibleChanged(bool visible)
        {
            _uiScaleRow.Discard();
        }

        public override void OnLoad()
        {
            base.OnLoad();

            isShowWnd = true;
        }

        public override void OnChangedSceneLevel(Scene scene, LoadSceneMode sceneMode)
        {
            if (plugin.isEnable)
            {
                return;
            }

            selectedItem = null;
            _mouseOverMenu = null;
            _mouseOverItem = null;
            _mouseOverFrameCount = 0;
            _focusedItem = null;

            InvalidateViewCache();
            _flatViewItem.RemoveAllChildren();

            ResetCurrentDirItem();
        }

        private void InitGUI()
        {
            if (_initializedGUI)
            {
                return;
            }
            _initializedGUI = true;

            ResetCurrentDirItem();

            gsHiddenButton.normal.background = GUIView.CreateColorTexture(new Color(0, 0, 0, 0));
            UpdateItemLabelBGAlpha();
        }

        private void UpdateItemLabelBGAlpha()
        {
            GUIView.gsTileLabel.normal.background = GUIView.CreateColorTexture(new Color(0, 0, 0, config.itemNameBGAlpha));
        }

        internal static bool IsPlacementKey(KeyCode key)
            => key == KeyCode.Return || key == KeyCode.KeypadEnter;

        private void HandlePlacementKey(Event ev)
        {
            if (ev.type != EventType.KeyDown || !IsPlacementKey(ev.keyCode)
                || !isShowWnd || !isTabVisible || !isModelMode || !SelfModelPlacer.instance.hasPreview
                || !canCreateSelectedModel || modItemManager.isLoading || windowManager.isTyping
                || !string.IsNullOrEmpty(Input.compositionString)
                || ComboBoxPopupWindow.instance.isOpen || DialogPopupWindow.instance.isOpen) return;

            ev.Use();
            CreateSelectedModel();
        }

        public override void OnGUI()
        {
            HandlePlacementKey(Event.current);
            if (_naviWidth != config.naviWidth)
            {
                _naviWidth = config.naviWidth;
                InitView();
            }

            base.OnGUI();

            if (!isShowWnd || !isTabVisible)
            {
                return;
            }

            if (FreeCameraManager.instance.pickingDestination && !windowManager.isMouseOverWindow)
            {
                var mouse = Event.current.mousePosition;
                var canMove = FreeCameraManager.instance.canMoveHere;
                var rect = new Rect(mouse.x + 16, mouse.y + 16, 254, 26);
                if (rect.xMax > Screen.width) rect.x = mouse.x - rect.width - 16;
                if (rect.yMax > Screen.height) rect.y = mouse.y - rect.height - 16;
                var color = GUI.color;
                GUI.color = new Color(0.04f, 0.06f, 0.08f, 0.92f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = canMove ? new Color(0.4f, 1f, 0.65f) : new Color(1f, 0.5f, 0.45f);
                GUI.DrawTexture(new Rect(rect.x, rect.y, 4, rect.height), Texture2D.whiteTexture);
                GUI.Box(rect, canMove ? "移動可　左クリックで移動・右で取消" : "移動不可　別の床を選択・右で取消");
                GUI.color = color;
            }

            // GUI.Window は入れ子にできないため、variation は本体窓のコールバックの外で兄弟ウィンドウとして描く
            var scale = GUIScale.scale;
            Vector2 offset;
            offset.x = windowRect.x + windowRect.width;
            offset.y = windowRect.y;

            if (isVariationVisible)
            {
                _variationWindowRect.width = VARIATION_WIDTH;
                _variationWindowRect.height = windowRect.height / scale;
                _variationWindowRect.position = offset;

                _variationWindowRect = GUIScale.Window(VARIATION_WINDOW_ID, _variationWindowRect, DrawVariationWindow, "", gsWin);
                MTEUtils.ResetInputOnScroll(GUIScale.ToScreenRect(_variationWindowRect));

                var diffPosition = _variationWindowRect.position - offset;
                var rect = windowRect;
                rect.position += diffPosition;
                windowRect = rect;

                offset.x += VARIATION_WIDTH * scale;
            }

            if (_mouseOverItem != null || _mouseOverMenu != null)
            {
                if (Time.frameCount > _mouseOverFrameCount + 5)
                {
                    _mouseOverItem = null;
                    _mouseOverMenu = null;
                }
            }
        }

        private void ExpandParentItem(DirItem item)
        {
            if (item == null)
            {
                return;
            }

            var parent = item.parent as DirItem;
            while (parent != null)
            {
                parent.isExpanded = true;
                parent = parent.parent as DirItem;
            }

            if (item == modItemManager.modelRootItem)
            {
                modItemManager.UpdateModelItems();
            }
        }

        private List<DirItem> _currentDirHistory = new List<DirItem>(16);
        private int _currentDirIndex = -1;

        private DirItem currentDirItem
        {
            get => _currentDirHistory.GetOrDefault(_currentDirIndex);
            set
            {
                if (_currentDirIndex >= 0)
                {
                    _currentDirHistory.RemoveRange(_currentDirIndex + 1, _currentDirHistory.Count - _currentDirIndex - 1);
                }
                _currentDirHistory.Add(value);
                _currentDirIndex = _currentDirHistory.Count - 1;
            }
        }

        private bool canNextCurrentDirItem => _currentDirIndex < _currentDirHistory.Count - 1;
        private bool canPrevCurrentDirItem => _currentDirIndex > 0;

        private void SaveScrollPosition()
        {
            if (currentDirItem != null)
            {
                currentDirItem.scrollPosition = _contentView.scrollPosition;
                currentDirItem.scrollContentSize = _contentView.scrollViewContentRect.size;
            }
        }

        private void LoadScrollPosition()
        {
            if (currentDirItem != null)
            {
                _contentView.scrollPosition = currentDirItem.scrollPosition;
                _contentView.scrollViewContentRect.size = currentDirItem.scrollContentSize;
            }
        }

        private void SetCurrentDirItem(DirItem item)
        {
            if (item == null || !item.isDir)
            {
                return;
            }

            if (_contentMode == ContentMode.設定)
            {
                _contentMode = ContentMode.モデル;
            }

            ExpandParentItem(item);

            if (currentDirItem == item)
            {
                return;
            }

            SaveScrollPosition();
            currentDirItem = item;
            LoadScrollPosition();

            _focusedItem = item;
            selectedItem = null;
            InvalidateViewCache();
        }

        private void ResetCurrentDirItem()
        {
            _currentDirHistory.Clear();
            _currentDirIndex = -1;
            SetCurrentDirItem(rootItem);
        }

        private void NextCurrentDirItem()
        {
            if (canNextCurrentDirItem)
            {
                SaveScrollPosition();
                _currentDirIndex++;
                LoadScrollPosition();
            }

            if (_contentMode == ContentMode.設定)
            {
                _contentMode = ContentMode.モデル;
            }

            var item = currentDirItem;
            ExpandParentItem(item);

            _focusedItem = item;
            selectedItem = null;
            InvalidateViewCache();
        }

        private void PrevCurrentDirItem()
        {
            if (canPrevCurrentDirItem)
            {
                SaveScrollPosition();
                _currentDirIndex--;
                LoadScrollPosition();
            }

            if (_contentMode == ContentMode.設定)
            {
                _contentMode = ContentMode.モデル;
            }

            var item = currentDirItem;
            ExpandParentItem(item);

            _focusedItem = item;
            selectedItem = null;
            InvalidateViewCache();
        }

        private GUIComboBox<DirItem> _categoryComboBox = new GUIComboBox<DirItem>
        {
            getName = (item, _) => item != null ? item.name : "",
            buttonSize = new Vector2(100, 20),
            contentSize = new Vector2(100, 300),
        };

        private void DrawCategoryComboBox(GUIView view)
        {
            var items = _categoryComboBox.items;
            items.Clear();

            items.Add(rootItem);
            foreach (var child in rootItem.children)
            {
                items.Add(child as DirItem);
            }

            _categoryComboBox.currentIndex = items.IndexOf(GetCategoryItem(currentDirItem));

            _categoryComboBox.DrawButton(view);
        }

        private static DirItem GetCategoryItem(DirItem item)
        {
            var current = item;
            while (current != null && current.parent != rootItem)
            {
                current = current.parent as DirItem;
            }
            return current ?? rootItem;
        }

        private readonly static List<string> _itemSortTypeNames = new List<string>
        {
            "基本昇順",
            "基本降順",
            "名前昇順",
            "名前降順",
            "更新日時昇順",
            "更新日時降順",
        };

        private readonly static List<Texture2D> _itemSortTypeTextures = new List<Texture2D>
        {
            PluginInfo.SortDefaultAscIconTexture,
            PluginInfo.SortDefaultDescIconTexture,
            PluginInfo.SortNameAscIconTexture,
            PluginInfo.SortNameDescIconTexture,
            PluginInfo.SortTimeAscIconTexture,
            PluginInfo.SortTimeDescIconTexture,
        };

        private GUIComboBox<ItemSortType> _itemSortTypeComboBox = new GUIComboBox<ItemSortType>
        {
            items = MTEUtils.GetEnumValues<ItemSortType>(),
            getName = (sortType, index) => _itemSortTypeNames.GetOrDefault(index, string.Empty),
            getTexture = (sortType, index) => _itemSortTypeTextures.GetOrDefault(index),
            buttonSize = new Vector2(20, 20),
            contentSize = new Vector2(120, 300),
            showArrow = false,
        };

        private GUIView.DragInfo _naviWidthDragInfo = new GUIView.DragInfo();

        private ContentMode _contentMode
        {
            get => config.contentMode;
            set
            {
                if (config.contentMode == value)
                {
                    return;
                }
                config.contentMode = value;
                config.dirty = true;
            }
        }

        protected override void DrawContent()
        {
            InitGUI();

            float newScale;
            if (_uiScaleRow.TryCommit(GUIScale.ClampScale(config.uiScale), out newScale))
            {
                config.uiScale = newScale;
                config.dirty = true;
            }

            _rootView.ResetLayout();

            DrawInfo();
            DrawNavi();

            if (modItemManager.isLoading)
            {
                DrawContentLoading();
            }
            else
            {
                DrawMainContent();
            }

            DrawFooter();

            ComboBoxPopupWindow.instance.ProcessFocus(_rootView, this);
        }

        private void DrawVariationWindow(int id)
        {
            DrawVariation();
            ComboBoxPopupWindow.instance.ProcessFocus(
                _variationView, this, () => _variationWindowRect);
            GUI.DragWindow();
        }

        private void DrawInfo()
        {
            var view = _infoView;
            view.ResetLayout();

            view.padding = new Vector2(10, 5);

            view.SetEnabled(!modItemManager.isLoading && !ComboBoxPopupWindow.instance.IsOpenFor(this));

            DrawMainInfo();
            if (_contentMode == ContentMode.モデル)
            {
                DrawModelInfo();
            }
            else
            {
                DrawSettingInfo();
            }
            DrawPathInfo();

            view.DrawHorizontalLine(Color.gray);
        }

        private void DrawMainInfo()
        {
            var view = _infoView;

            view.BeginHorizontal();

            view.DrawLabel("編集モード", 80, 20, style: GUIView.gsLabelRight);

            _contentMode = view.DrawTabs(_contentMode, 60, 20);

            view.DrawLabel("表示", 40, 20, style: GUIView.gsLabelRight);

            if (!modItemManager.isLoading)
            {
                DrawCategoryComboBox(view);
                var camera = FreeCameraManager.instance;
                if (camera.isActive && view.DrawButton(camera.pickingDestination ? "指定取消" : "移動先指定",
                    85, 20, PlayerEscape.CanEscape, tooltip: "床を左クリックしてプレイヤーを移動。右クリックで取消"))
                {
                    camera.ToggleDestination();
                }
                if (view.DrawButton("脱出", 50, 20, PlayerEscape.CanEscape, tooltip: "近くの空いた地面にプレイヤーを移動")
                    && !PlayerEscape.TryEscape())
                {
                    MTEUtils.ShowDialog("近くに移動できる地面が見つかりませんでした。");
                }
            }

            view.EndLayout();
        }

        private void DrawModelInfo()
        {
            var view = _infoView;

            DrawModelPlacementRow(view);
        }

        private void DrawModelPlacementRow(GUIView view)
        {
            view.BeginHorizontal();

            try
            {
                if (view.DrawButton("配置", 50, 20, canCreateSelectedModel, tooltip: "仮配置中は Enter でも配置"))
                {
                    CreateSelectedModel();
                }

                if (view.DrawButton("操作", 50, 20))
                {
                    windowManager.modelOperationWindow.ToggleVisible();
                }

                ModelOperationWindow.DrawModelAction(view);

                view.DrawToggle("フリーカメラ", config.freeCameraEnabled, 100, 20, newValue =>
                {
                    config.freeCameraEnabled = newValue;
                    config.dirty = true;
                });

                var placer = SelfModelPlacer.instance;
                view.DrawDragFloatField(new GUIView.DragFloatFieldOption
                {
                    label = "初期スケール",
                    labelWidth = 85,
                    fieldWidth = 55,
                    fieldType = FloatFieldType.F3,
                    dragSensitivity = ModelTransformRowDrawer.ScaleSensitivity,
                    value = placer.initialScale,
                    minValue = 0.001f,
                    maxValue = float.MaxValue,
                    onChanged = value => { if (!float.IsNaN(value)) placer.initialScale = value; },
                    onReset = () => placer.initialScale = 1f,
                });
                view.DrawDragFloatField(new GUIView.DragFloatFieldOption
                {
                    label = "回転",
                    labelWidth = 35,
                    fieldWidth = 65,
                    dragSensitivity = ModelTransformRowDrawer.RotationSensitivity,
                    value = placer.initialYaw,
                    onChanged = value => { if (!float.IsNaN(value) && !float.IsInfinity(value)) placer.initialYaw = value; },
                    onReset = () => placer.initialYaw = 0f,
                });
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }

            view.EndLayout();
        }

        private void DrawSettingInfo()
        {
            var view = _infoView;

            view.BeginHorizontal();

            view.DrawLabel("設定", 50, 20, style: GUIView.gsLabelRight);

            view.EndLayout();
        }

        private void DrawPathInfo()
        {
            var view = _infoView;

            if (currentDirItem == null || _contentMode == ContentMode.設定)
            {
                view.AddSpace(20);
                return;
            }

            view.margin = 0;

            view.BeginHorizontal();
            {
                if (view.DrawButton("<", 20, 20, canPrevCurrentDirItem))
                {
                    PrevCurrentDirItem();
                }

                if (view.DrawButton(">", 20, 20, canNextCurrentDirItem))
                {
                    NextCurrentDirItem();
                }

                var searchWidth = 170;
                var pathWidth = _windowWidth - view.padding.x * 2 - view.currentPos.x - searchWidth;
                var pathButtonWidth = 20 * 3 + 10 + TAG_FILTER_WIDTH;

                {
                    view.DrawBox(pathWidth - pathButtonWidth, 20);

                    {
                        var name = modItemManager.rootItem.name;
                        var nameWidth = GUIView.gsButton.CalcSize(new GUIContent(name)).x;

                        if (view.DrawButton(name, nameWidth, 20, style: gsHiddenButton))
                        {
                            SetCurrentDirItem(rootItem);
                        }
                    }

                    var names = currentDirItem.itemPath.Split(Path.DirectorySeparatorChar);
                    var subPath = "";
                    for (int i = 0; i < names.Length; i++)
                    {
                        var name = names[i];
                        if (string.IsNullOrEmpty(name))
                        {
                            continue;
                        }

                        view.DrawLabel("\\", 5, 20);

                        subPath = subPath == "" ? name : MTEUtils.CombinePaths(subPath, name);

                        var nameWidth = GUIView.gsButton.CalcSize(new GUIContent(name)).x;

                        if (view.DrawButton(name, nameWidth, 20, style: gsHiddenButton))
                        {
                            SetCurrentDirItem(modItemManager.GetItemByPath<DirItem>(subPath));
                        }
                    }

                    var searchRootItem = modItemManager.searchRootItem;
                    if (!modItemManager.isLoading &&
                        currentDirItem == searchRootItem &&
                        modItemManager.searchTargetDirItem != null)
                    {
                        var item = modItemManager.searchTargetDirItem;
                        
                        var seachDescription = string.Format(" [{0}] ({1})", item.itemPath, searchRootItem.children?.Count);
                        view.DrawLabel(seachDescription, -1, 20, textColor: new Color(0.5f, 0.5f, 0.5f));
                    }
                }

                {
                    view.currentPos.x = _windowWidth - view.padding.x * 2 - searchWidth - pathButtonWidth;

                    var fullPath = currentDirItem.fullPath;
                    if (view.DrawTextureButton(PluginInfo.OpenIconTexture, 20, 20, enabled: !string.IsNullOrEmpty(fullPath)))
                    {
                        MTEUtils.OpenDirectory(fullPath);
                    }

                    var flatViewIcon = currentDirItem.isFlatView
                        ? PluginInfo.FlatViewOnIconTexture
                        : PluginInfo.FlatViewOffIconTexture;
                    if (view.DrawTextureButton(flatViewIcon, 20, 20, enabled: currentDirItem.canFlatView))
                    {
                        currentDirItem.isFlatView = !currentDirItem.isFlatView;
                    }

                    _itemSortTypeComboBox.currentItem = config.itemSortType;
                    _itemSortTypeComboBox.onSelected = (sortType, _) =>
                    {
                        config.itemSortType = sortType;
                        config.dirty = true;
                        modItemManager.SortAllItems();
                        InvalidateViewCache();
                    };
                    _itemSortTypeComboBox.DrawTextureButton(view);

                    if (modItemManager.isLoading)
                    {
                        _tagFilter.Invalidate();
                    }
                    else
                    {
                        if (Event.current.type == EventType.Layout)
                        {
                            var tagOptions = _tagFilterComboBox.items;
                            _tagFilter.Refresh(GetViewSourceItem(), tagOptions);
                            _tagFilterComboBox.currentIndex = tagOptions.IndexOf(_tagFilter.selectedTag);
                        }
                        _tagFilterComboBox.DrawButton(view);
                    }
                }

                {
                    view.currentPos.x = _windowWidth - view.padding.x * 2 - searchWidth;

                    view.DrawTextField(new GUIView.TextFieldOption
                    {
                        width = searchWidth - 20,
                        value = modItemManager.searchPattern,
                        onChanged = value =>
                        {
                            modItemManager.searchPattern = value;
                            _searchScheduledTime = Time.realtimeSinceStartup + SEARCH_DEBOUNCE_SECONDS;
                        },
                        hiddenButton = true,
                        controlName = SEARCH_FIELD_CONTROL_NAME,
                    });

                    RestoreSearchFieldFocus();

                    if (view.DrawTextureButton(PluginInfo.SearchIconTexture, 20, 20))
                    {
                        ExecuteSearch();
                    }
                }
            }
            view.EndLayout();

            view.AddSpace(5);

            view.margin = GUIView.defaultMargin;
        }

        private void ExecuteSearch()
        {
            _searchScheduledTime = -1f;

            if (string.IsNullOrEmpty(modItemManager.searchPattern))
            {
                if (currentDirItem == modItemManager.searchRootItem)
                {
                    SetCurrentDirItem(modItemManager.searchTargetDirItem ?? rootItem);
                }
                return;
            }

            modItemManager.UpdateSearchItems(currentDirItem);
            SetCurrentDirItem(modItemManager.searchRootItem);
        }

        /// <summary>パスバーのボタン数が変わると IMGUI のコントロール ID がずれて検索バーのフォーカスが外れるため、コントロール名で取り戻す</summary>
        private void RestoreSearchFieldFocus()
        {
            if (_searchFocusRestoreStep == SearchFocusRestoreStep.RequestFocus)
            {
                GUI.FocusControl(SEARCH_FIELD_CONTROL_NAME);
                _searchFocusRestoreStep = SearchFocusRestoreStep.MoveCaretToEnd;
                return;
            }

            if (_searchFocusRestoreStep != SearchFocusRestoreStep.MoveCaretToEnd)
            {
                return;
            }

            // GUI.FocusControl は次に同名コントロールを描いたときに反映される
            if (GUI.GetNameOfFocusedControl() != SEARCH_FIELD_CONTROL_NAME ||
                GUIUtility.keyboardControl == 0)
            {
                if (Time.realtimeSinceStartup >= _searchFocusRestoreLimitTime)
                {
                    _searchFocusRestoreStep = SearchFocusRestoreStep.None;
                }
                return;
            }

            // フォーカスが戻ると TextEditor が作り直され、キャレットが先頭に戻る
            var editor = GUIUtility.GetStateObject(
                typeof(TextEditor), GUIUtility.keyboardControl) as TextEditor;
            if (editor != null)
            {
                editor.MoveTextEnd();
            }

            _searchFocusRestoreStep = SearchFocusRestoreStep.None;
        }

        public override void Update()
        {
            base.Update();

            if (!isShowWnd || !isTabVisible)
            {
                _searchScheduledTime = -1f;
                _searchFocusRestoreStep = SearchFocusRestoreStep.None;
                return;
            }

            if (_searchScheduledTime < 0f ||
                Time.realtimeSinceStartup < _searchScheduledTime)
            {
                return;
            }

            var prevDirItem = currentDirItem;
            ExecuteSearch();

            if (currentDirItem != prevDirItem)
            {
                _searchFocusRestoreStep = SearchFocusRestoreStep.RequestFocus;
                _searchFocusRestoreLimitTime =
                    Time.realtimeSinceStartup + SEARCH_FOCUS_RESTORE_TIMEOUT;
            }
        }

        private void DrawNavi()
        {
            var view = _naviView;
            view.ResetLayout();
            view.SetEnabled(!ComboBoxPopupWindow.instance.IsOpenFor(this));

            view.padding = Vector2.zero;
            view.margin = 0;

            view.BeginScrollView();
            {
                if (!modItemManager.isLoading)
                {
                    DrawNaviItem(rootItem);
                }
            }
            view.EndScrollView();
        }

        private void DrawNaviItem(DirItem item, int depth = 0)
        {
            var view = _naviView;

            view.BeginHorizontal();
            {
                if (view.currentPos.y + 20 < view.scrollPosition.y &&
                    view.currentPos.y > view.scrollPosition.y + view.scrollViewRect.height)
                {
                    view.DrawEmpty(20, 20);
                }
                else
                {
                    view.currentPos.x += depth * 14;

                    if (item.GetDirCount(false) > 0)
                    {
                        if (view.DrawButton(item.isExpanded ? "-" : "+", 20, 20))
                        {
                            item.isExpanded = !item.isExpanded;
                            _focusedItem = item;
                        }
                    }
                    else
                    {
                        view.currentPos.x += 20;
                    }

                    var labelColor = item == currentDirItem ? GUIView.option.accentColor : Color.white;
                    if (view.DrawButton(GetNaviLabel(item), -1, 20, color: labelColor, style: GUIView.gsLabel))
                    {
                        SetCurrentDirItem(item);
                    }
                }
            }
            view.EndLayout();

            float focusedTopY = 0;
            if (item == _focusedItem)
            {
                focusedTopY = view.currentPos.y - 20;
            }

            if (item.isExpanded)
            {
                foreach (var child in item.children)
                {
                    if (child.isDir && child.children.Count > 0)
                    {
                        DrawNaviItem(child as DirItem, depth + 1);
                    }
                }
            }

            if (item == _focusedItem)
            {
                if (view.scrollPosition.y + view.scrollViewRect.height < view.currentPos.y)
                {
                    view.scrollPosition.y = view.currentPos.y + 20 - view.scrollViewRect.height;
                }
                if (view.scrollPosition.y > focusedTopY)
                {
                    view.scrollPosition.y = focusedTopY;
                }
                _focusedItem = null;
            }
        }

        private readonly Dictionary<DirItem, string> _naviLabels = new Dictionary<DirItem, string>(1024);
        private int _naviLabelsTreeVersion = -1;

        /// <summary>「名前 (中のアイテムの数)」。ツリーが変わるまで使い回す</summary>
        private string GetNaviLabel(DirItem item)
        {
            var treeVersion = ModItemManager.treeVersion;
            if (_naviLabelsTreeVersion != treeVersion)
            {
                _naviLabels.Clear();
                _naviLabelsTreeVersion = treeVersion;
            }

            string label;
            if (!_naviLabels.TryGetValue(item, out label))
            {
                label = $"{item.name} ({item.GetFileCount(true):N0})";
                _naviLabels[item] = label;
            }
            return label;
        }

        private void DrawContentLoading()
        {
            var view = _contentView;
            view.ResetLayout();
            view.SetEnabled(!ComboBoxPopupWindow.instance.IsOpenFor(this));

            var loadState = modItemManager.loadState;
            var modMenuLoadedIndex = modItemManager.modMenuLoadedIndex;
            var modMenuTotalCount = modItemManager.modMenuTotalCount;

            switch (loadState)
            {
                case ModItemManager.LoadState.LoadModItems:
                    view.DrawLabel("Loading Mod Items... " + modMenuLoadedIndex + "/" + modMenuTotalCount, -1, 20);
                    break;
                case ModItemManager.LoadState.CollectVariationMenu:
                    view.DrawLabel("Collecting Variation Menu...", -1, 20);
                    break;
                default:
                    view.DrawLabel("Loading...", -1, 20);
                    break;
            }
        }

        private void DrawMainContent()
        {
            switch (_contentMode)
            {
                case ContentMode.モデル:
                    DrawContentMain();
                    break;
                case ContentMode.設定:
                    DrawContentSetting();
                    break;
            }
        }

        private TempDirItem _flatViewItem = new TempDirItem
        {
            children = new List<ITileViewContent>(1024),
            notifiesTreeChange = false,
        };

        private static readonly string AllTagsLabel = "すべて";
        private static readonly int TAG_FILTER_WIDTH = 90;

        private readonly ItemTagFilter _tagFilter = new ItemTagFilter();

        private GUIComboBox<string> _tagFilterComboBox = new GUIComboBox<string>
        {
            getName = (tag, _) => string.IsNullOrEmpty(tag) ? AllTagsLabel : tag,
            buttonSize = new Vector2(TAG_FILTER_WIDTH, 20),
            contentSize = new Vector2(TAG_FILTER_WIDTH + 30, 300),
            showArrow = false,
        };

        private void InvalidateViewCache()
        {
            _flatViewItem.itemPath = "";
            _tagFilter.Invalidate();
        }

        private DirItem GetViewSourceItem()
        {
            if (currentDirItem == null || !currentDirItem.isFlatView)
            {
                return currentDirItem;
            }

            if (_flatViewItem.itemPath != currentDirItem.itemPath)
            {
                MTEUtils.LogDebug("Update FlatView: " + currentDirItem.itemPath);
                _flatViewItem.itemPath = currentDirItem.itemPath;
                _flatViewItem.RemoveAllChildren();
                currentDirItem.GetAllFiles(_flatViewItem.children);
                ModItemManager.SortItemChildren(_flatViewItem);
            }
            return _flatViewItem;
        }

        private void DrawContentMain()
        {
            var view = _contentView;
            view.ResetLayout();
            view.SetEnabled(!ComboBoxPopupWindow.instance.IsOpenFor(this));

            // 描画中に currentDirItem を差し替えると IMGUI のコントロール ID がずれるため次フレームに回す
            if (view.ConsumeRightClickInView())
            {
                MTEUtils.ExecuteNextFrame(PrevCurrentDirItem);
            }

            if (currentDirItem?.children.Count == 0)
            {
                view.DrawLabel("アイテムがありません", -1, 20);
            }
            else if (_tagFilter.isActive && _tagFilter.filteredItem.children.Count == 0)
            {
                view.DrawLabel("タグ「" + _tagFilter.selectedTag + "」に一致するアイテムがありません", -1, 20);
            }
            else
            {
                DirItem targetItem = _tagFilter.isActive
                    ? _tagFilter.filteredItem
                    : GetViewSourceItem();

                view.DrawTileView(
                    targetItem,
                    -1,
                    view.viewRect.height,
                    120,
                    110,
                    item =>
                    {
                        // 選択処理は一覧の children を書き換えることがあり、描画中に行うと DrawTileView の列挙が壊れるため次フレームに回す
                        MTEUtils.ExecuteNextFrame(() =>
                        {
                            selectedItem = item as ModItemBase;
                            OnItemSelected(selectedItem);
                            CheckItemDoubleClick(selectedItem);
                        });
                    },
                    item =>
                    {
                        _mouseOverItem = item as ModItemBase;
                        _mouseOverFrameCount = Time.frameCount;
                    },
                    item =>
                    {
                        MTEUtils.ExecuteNextFrame(() =>
                        {
                            OnItemDeleted(item as ModItemBase);
                        });
                    });
            }
        }

        private static List<string> _duplicatedModsSearchPatterns = new List<string> { "*.menu", "*.mod", "*.model" };
        private string _com3d2DirectoryInput;

        private void DrawCom3d2Directory(GUIView view)
        {
            var automatic = string.IsNullOrWhiteSpace(config.com3d2Directory);
            var mode = automatic ? "自動（レジストリ）" : "手動";
            var status = string.IsNullOrEmpty(modItemManager.com3d2Directory) ? "未登録"
                : modItemManager.com3d2ItemCount == 0 ? "公式アイテムなし" : $"公式 {modItemManager.com3d2ItemCount} 件";
            view.DrawLabel($"COM3D2 本体フォルダー　{mode}　{status}", -1, 20,
                tooltip: "本体直下の Mod、GameData の .arc、resources.assets からアイテムを読み込みます");

            view.BeginHorizontal();
            {
                var width = view.GetDrawRect(-1, 20).width - 150 - view.margin * 2;
                view.DrawTextField(_com3d2DirectoryInput ?? modItemManager.com3d2Directory, width, 20,
                    value => _com3d2DirectoryInput = value);
                if (view.DrawButton("適用", 60, 20, _com3d2DirectoryInput != null))
                    ApplyCom3d2Directory(_com3d2DirectoryInput.Trim().Trim('"'));
                if (view.DrawButton("自動に戻す", 90, 20, !automatic || _com3d2DirectoryInput != null))
                    ApplyCom3d2Directory("");
            }
            view.EndLayout();
        }

        private void ApplyCom3d2Directory(string directory)
        {
            _com3d2DirectoryInput = null;
            config.com3d2Directory = directory;
            config.dirty = true;
            modItemManager.Load(rebuild: true);
        }

        private void DrawContentSetting()
        {
            var view = _contentSettingView;
            view.ResetLayout();
            view.SetEnabled(!ComboBoxPopupWindow.instance.IsOpenFor(this));

            view.BeginScrollView();
            {
                _uiScaleRow.Draw(view, "UI 倍率 %", 200, GUIScale.ClampScale(config.uiScale), true);

                view.DrawToggle("ModアイテムをMPN毎に表示する", config.groupModItemsByMPN, 200, 20, newValue =>
                {
                    config.groupModItemsByMPN = newValue;
                    config.dirty = true;
                    modItemManager.Load(rebuild: true);
                });

                view.DrawToggle("アイテム選択時に詳細ログ表示", config.dumpItemInfo, 200, 20, newValue =>
                {
                    config.dumpItemInfo = newValue;
                    config.dirty = true;
                });

                view.DrawToggle("メニューの説明欄も検索する", config.setumeiSerch, 200, 20, newValue =>
                {
                    config.setumeiSerch = newValue;
                    config.dirty = true;
                });

                view.BeginHorizontal();
                {
                    view.DrawLabel("アイテム名 背景透過度", 200, 20);

                    view.DrawSliderValue(new GUIView.SliderOption
                    {
                        min = 0f,
                        max = 1f,
                        step = 0.01f,
                        defaultValue = 0.7f,
                        value = config.itemNameBGAlpha,
                        onChanged = newValue =>
                        {
                            config.itemNameBGAlpha = newValue;
                            config.dirty = true;
                            UpdateItemLabelBGAlpha();
                        },
                    });
                }
                view.EndLayout();

                view.BeginHorizontal();
                {
                    view.DrawLabel("タグ 背景透過度", 200, 20);

                    view.DrawSliderValue(new GUIView.SliderOption
                    {
                        min = 0f,
                        max = 1f,
                        step = 0.01f,
                        defaultValue = 0.9f,
                        value = config.tagBGAlpha,
                        onChanged = newValue =>
                        {
                            config.tagBGAlpha = newValue;
                            config.dirty = true;
                        },
                    });
                }
                view.EndLayout();

                view.BeginHorizontal();
                {
                    view.DrawLabel("フラットビューの基本アイテム数", 200, 20);

                    view.DrawSliderValue(new GUIView.SliderOption
                    {
                        fieldType = FloatFieldType.Int,
                        min = 0,
                        max = 128,
                        step = 1,
                        defaultValue = Config.DefaultFlatViewItemCount,
                        value = config.flatViewItemCount,
                        onChanged = newValue =>
                        {
                            config.flatViewItemCount = (int) newValue;
                            config.dirty = true;
                        },
                    });
                }
                view.EndLayout();

                view.BeginHorizontal();
                {
                    view.DrawLabel("履歴の最大保存数", 200, 20);

                    view.DrawSliderValue(new GUIView.SliderOption
                    {
                        fieldType = FloatFieldType.Int,
                        min = 1,
                        max = 500,
                        step = 1,
                        defaultValue = 100,
                        value = config.maxItemHistoryCount,
                        onChanged = newValue =>
                        {
                            config.maxItemHistoryCount = (int) newValue;
                            config.dirty = true;

                            itemHistoryManager.Trim();
                            modItemManager.UpdateHistoryItems();
                        },
                    });

                    if (view.DrawButton("履歴をクリア", 100, 20))
                    {
                        itemHistoryManager.Clear();
                        modItemManager.UpdateHistoryItems();
                    }
                }
                view.EndLayout();

                ModelLayerRowDrawer.Draw(view, new ModelLayerRowOption
                {
                    label = "配置モデルの既定レイヤー",
                    labelWidth = 200,
                    height = 20,
                    getLayerType = () => config.defaultModelLayerType,
                    setLayerType = value =>
                    {
                        config.defaultModelLayerType = value;
                        config.dirty = true;
                    },
                });

                view.DrawToggle("モデル選択時のハイライト", config.modelSelectHighlight, 200, 20, newValue =>
                {
                    config.modelSelectHighlight = newValue;
                    config.dirty = true;

                    SelfModelPlacer.instance.RefreshHighlight();
                });

                DrawCom3d2Directory(view);

                view.BeginHorizontal();
                {
                    view.DrawLabel("重複ファイルチェック", 150, 20);

                    var patterns = new List<string>
                    {
                        "*.menu",
                        "*.mod",
                        "*.model",
                        "*.tex",
                    };

                    foreach (var pattern in patterns)
                    {
                        var enabled = _duplicatedModsSearchPatterns.Contains(pattern);

                        view.DrawToggle(pattern, enabled, 60, 20, newValue =>
                        {
                            if (newValue)
                            {
                                _duplicatedModsSearchPatterns.Add(pattern);
                            }
                            else
                            {
                                _duplicatedModsSearchPatterns.Remove(pattern);
                            }
                        });
                    }

                    if (view.DrawButton("出力", 60, 20))
                    {
                        modItemManager.DumpDuplicatedMods(_duplicatedModsSearchPatterns);
                    }
                }
                view.EndLayout();

                view.AddSpace(20);

                view.DrawHorizontalLine(Color.gray);

                view.BeginHorizontal();
                {
                    if (view.DrawButton("アイテム更新", 150, 20))
                    {
                        modItemManager.Load();
                    }

                    if (view.DrawButton("設定をリセット", 150, 20))
                    {
                        MTEUtils.ShowConfirmDialog("設定を初期化しますか？", () =>
                        {
                            _com3d2DirectoryInput = null;
                            configManager.ResetConfig();
                            modItemManager.Load(rebuild: true);
                        }, null);
                    }

                    if (view.DrawButton("キャッシュを再構築", 150, 20))
                    {
                        MTEUtils.ShowConfirmDialog("キャッシュを再構築しますか？", () =>
                        {
                            modItemManager.DeleteMenuCache();
                            modItemManager.Load(reset: true);
                        }, null);
                    }
                }
                view.EndLayout();
            }
            view.EndScrollView();
        }

        private void OnItemSelected(ModItemBase item)
        {
            if (config.GetKey(KeyBindType.OpenExplorer))
            {
                if (!string.IsNullOrEmpty(item.fullPath))
                {
                    MTEUtils.OpenDirectory(item.fullPath);
                }
                return;
            }

            if (item.isDir)
            {
                SetCurrentDirItem(item as DirItem);
            }
            else
            {
                if (config.dumpItemInfo)
                {
                    MTEUtils.Log("name: {0}", item.name);
                    MTEUtils.Log("setumei: {0}", item.setumei);
                    MTEUtils.Log("itemType: {0}", item.itemType);
                    MTEUtils.Log("itemName: {0}", item.itemName);
                    MTEUtils.Log("itemPath: {0}", item.itemPath);

                    if (item is MenuItem menuItem)
                    {
                        menuItem.menu?.Dump();
                    }
                }

                if (item is IModelItem modelItem)
                {
                    modelPlacerManager.SelectModel(modelItem.model);
                }
            }
        }

        private void OnItemDeleted(ModItemBase item)
        {
            if (item != null)
            {
                MTEUtils.LogDebug("Item deleted: " + item.itemPath);
                modItemManager.DelItem(item);
            }
        }

        private void DrawVariation()
        {
            var view = _variationView;
            view.ResetLayout();
            view.SetEnabled(!ComboBoxPopupWindow.instance.IsOpenFor(this));

            view.padding = Vector2.zero;
            view.margin = 0;

            view.BeginScrollView();
            {
                var selectedMenuItem = this.selectedMenuItem;
                if (modItemManager.isLoading || selectedMenuItem == null)
                {
                    view.EndScrollView();
                    return;
                }

                if (selectedMenuItem.menuList?.Count > 0)
                {
                    var selectedMenu = selectedMenuItem.variationMenu;
                    foreach (var menu in selectedMenuItem.menuList)
                    {
                        DrawVariationMenu(menu, selectedMenu);
                    }
                }
            }
            view.EndScrollView();
        }

        private readonly static float DOUBLE_CLICK_INTERVAL = 0.3f;

        internal class DoubleClickTracker
        {
            private object _lastTarget = null;
            private float _lastTime = 0f;

            public bool TryConsume(object target)
            {
                var now = Time.realtimeSinceStartup;
                var isDoubleClick = _lastTarget == target
                    && now - _lastTime <= DOUBLE_CLICK_INTERVAL;

                _lastTarget = isDoubleClick ? null : target;
                _lastTime = now;

                return isDoubleClick;
            }
        }

        private DoubleClickTracker _variationDoubleClick = new DoubleClickTracker();
        private DoubleClickTracker _itemDoubleClick = new DoubleClickTracker();

        private void CheckVariationDoubleClick(MenuInfo menu, Rect drawRect)
        {
            var view = _variationView;
            var e = Event.current;

            if (!view.guiEnabled || e.type != EventType.MouseDown || e.button != 0
                || !drawRect.Contains(e.mousePosition))
            {
                return;
            }

            if (!_variationDoubleClick.TryConsume(menu))
            {
                return;
            }

            e.Use();

            selectedMenuItem.variationMenu = menu;
            CreateSelectedModel();
        }

        private void CheckItemDoubleClick(ModItemBase item)
        {
            if (item == null || item.isDir || !isModelMode || !canCreateSelectedModel)
            {
                SelfModelPlacer.instance.ClearPreview();
                return;
            }

            if (_itemDoubleClick.TryConsume(item))
            {
                CreateSelectedModel();
            }
            else
            {
                PreviewSelectedModel();
            }
        }

        private void PreviewSelectedModel()
        {
            var isPlacedModel = selectedItem is IModelItem;
            if (!isModelMode || isPlacedModel)
            {
                SelfModelPlacer.instance.ClearPreview();
                return;
            }
            modItemManager.PreviewModel(selectedItem);
        }

        private void CreateSelectedModel()
        {
            modItemManager.CreateModel(selectedItem);

            windowManager.modelOperationWindow.Activate();
        }

        private void DrawVariationMenu(MenuInfo menu, MenuInfo selectedMenu)
        {
            var view = _variationView;

            var selectedMenuItem = this.selectedMenuItem;
            if (selectedMenuItem == null)
            {
                return;
            }

            var drawRect = view.GetDrawRect(VARIATION_WIDTH - 20, VARIATION_WIDTH - 20);

            if (drawRect.position.y + drawRect.height < view.scrollPosition.y ||
                drawRect.position.y > view.scrollPosition.y + view.scrollViewRect.height)
            {
                view.NextElement(drawRect);
                return;
            }

            if (isModelMode)
            {
                CheckVariationDoubleClick(menu, drawRect);
            }

            var thum = textureManager.GetTexture(menu.iconName, menu.iconData);
            if (view.DrawTextureButton(thum, drawRect.width, drawRect.height, 10f, selectedMenu != menu))
            {
                selectedMenuItem.variationMenu = menu;
                OnItemSelected(selectedItem);
                PreviewSelectedModel();
            }

            if (selectedMenu == menu)
            {
                view.DrawRectInternal(drawRect, GUIView.option.accentColor, 2);
            }

            if (drawRect.Contains(Event.current.mousePosition))
            {
                _mouseOverMenu = menu;
                _mouseOverFrameCount = Time.frameCount;
            }
        }

        public void DrawFooter()
        {
            var view = _footerView;
            view.ResetLayout();
            view.SetEnabled(!ComboBoxPopupWindow.instance.IsOpenFor(this));

            view.padding = Vector2.zero;
            view.margin = 0;

            view.BeginLayout(GUIView.LayoutDirection.Free);

            view.DrawBox(-1, 20);

            if (_mouseOverMenu != null)
            {
                var text = $"{_mouseOverMenu.name} {_mouseOverMenu.setumei}".Replace("\n", " ");
                view.DrawLabel(text, -1, 20);
            }
            else if (_mouseOverItem != null)
            {
                if (_mouseOverItem is MenuItem menuItem)
                {
                    var text = $"{menuItem.name} {menuItem.setumei}".Replace("\n", " ");
                    view.DrawLabel(text, -1, 20);
                }
                else if (_mouseOverItem is BgObjectItem bgObjectItem)
                {
                    var text = $"{bgObjectItem.name} [{bgObjectItem.tag}]";
                    view.DrawLabel(text, -1, 20);
                }
                else if (_mouseOverItem.itemType == ModItemType.Dir)
                {
                    view.DrawLabel(_mouseOverItem.itemPath, -1, 20);
                }
                else
                {
                    view.DrawLabel(_mouseOverItem.name, -1, 20);
                }
            }

            var footerRect = view.GetDrawRect(-1, 20);
            if (footerRect.Contains(Event.current.mousePosition) ||
                _naviWidthDragInfo.isDragging)
            {
                view.currentPos.x = config.naviWidth - 20;

                view.DrawDraggableButton("□", 20, 20,
                    _naviWidthDragInfo,
                    new Vector2(_naviWidth, 0f),
                    null,
                    value =>
                    {
                        config.naviWidth = (int)value.x;
                        config.naviWidth = Mathf.Clamp(config.naviWidth, MIN_NAVI_WIDTH, MAX_NAVI_WIDTH);
                        config.dirty = true;
                    });
            }

        }

    }
}
