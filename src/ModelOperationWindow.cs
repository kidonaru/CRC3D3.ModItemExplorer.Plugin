using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class ModelOperationWindow : DockableWindowBase
    {
        public readonly static int WINDOW_ID = 582880;

        public readonly static int MIN_WINDOW_WIDTH = 430;

        public static int MIN_WINDOW_HEIGHT =>
            HEADER_HEIGHT + (int)(GUIView.defaultPadding.y * 2 + GUIView.defaultMargin * 3)
            + ROW_HEIGHT * 2 + (int)GUIView.defaultMargin + MIN_MODEL_LIST_HEIGHT + HORIZONTAL_LINE_HEIGHT
            + (ROW_HEIGHT + (int)GUIView.defaultMargin) * BOTTOM_ROW_COUNT;

        public readonly static int ROW_HEIGHT = 20;

        public readonly static int MODEL_ROW_HEIGHT = 36;

        public readonly static int MIN_MODEL_LIST_HEIGHT = MODEL_ROW_HEIGHT * 2;

        private readonly static int BOTTOM_ROW_COUNT = 10;

        /// <summary>GUIView.DrawHorizontalLine が描く区切り線の高さ</summary>
        private readonly static int HORIZONTAL_LINE_HEIGHT = 1;

        public readonly static int BUTTON_WIDTH = 20;

        public readonly static int LABEL_WIDTH = 70;

        private enum TabType
        {
            操作,
            プリセット,
        }

        private TabType _tabType = TabType.操作;

        private bool _userVisible = true;

        private bool _prevIsModelMode = false;

        public void ToggleVisible()
        {
            _userVisible = !_userVisible;
        }

        /// <summary>モデル編集モード中に呼ぶ</summary>
        public override void Activate()
        {
            _userVisible = true;
            base.Activate();
        }

        private static WindowManager windowManager => WindowManager.instance;
        private static ModItemManager modItemManager => ModItemManager.instance;
        private static SelfModelPlacer placer => SelfModelPlacer.instance;
        private static Config config => ConfigManager.instance.config;

        protected override int windowId => WINDOW_ID;
        protected override string windowTitle => "モデル操作";
        protected override int minWidth => MIN_WINDOW_WIDTH;
        protected override int minHeight => MIN_WINDOW_HEIGHT;

        public StudioModelStatWrapper selectedModel
        {
            get => placer.selectedModel;
            set => placer.selectedModel = value;
        }

        private readonly ModelMaidAttachRowDrawer _maidAttachRowDrawer = new ModelMaidAttachRowDrawer();
        private readonly ModItemWindow.DoubleClickTracker _modelClick = new ModItemWindow.DoubleClickTracker();

        private readonly ModelParentRowDrawer _parentRowDrawer = new ModelParentRowDrawer();

        private string _presetName = "";
        private ModelNameDialog _nameDialog;
        private StudioModelStatWrapper _dragSource;
        private Vector2 _dragStart;
        private bool _dragging;
        private readonly HashSet<StudioModelStatWrapper> _collapsed = new HashSet<StudioModelStatWrapper>();
        private StudioModelStatWrapper _lastSelection;
        private StudioModelStatWrapper _lastParent;
        internal bool isNamingModel => _nameDialog != null;

        private List<string> _presetNames = new List<string>();

        private bool _presetNamesDirty = true;

        private GUIView _rootView = new GUIView();
        private GUIView _contentView = new GUIView();

        private int _windowWidth = MIN_WINDOW_WIDTH;
        private int _windowHeight = MIN_WINDOW_HEIGHT;

        public ModelOperationWindow()
        {
            this.windowIndex = 0;
        }

        protected override void LoadPlacement(out int x, out int y, out int width, out int height)
        {
            x = config.modelOperationWindowPosX;
            y = config.modelOperationWindowPosY;
            width = config.modelOperationWindowWidth;
            height = config.modelOperationWindowHeight;
        }

        protected override void StorePlacement(int x, int y, int width, int height)
        {
            config.modelOperationWindowPosX = x;
            config.modelOperationWindowPosY = y;
            config.modelOperationWindowWidth = width;
            config.modelOperationWindowHeight = height;
            config.dirty = true;
        }

        public override void Init()
        {
            base.Init();

            _windowWidth = (int)localWindowRect.width;
            _windowHeight = (int)localWindowRect.height;
            InitView();
        }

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
            _contentView.Init(0, headerHeight, _windowWidth, _windowHeight - headerHeight);

            _contentView.parent = _rootView;
        }

        public override void Update()
        {
            base.Update();

            placer.Update();

            if (isShowWnd && !windowManager.isTyping)
            {
                if (config.GetKeyDown(KeyBindType.Undo))
                {
                    placer.history.Undo();
                }
                else if (config.GetKeyDown(KeyBindType.Redo))
                {
                    placer.history.Redo();
                }
            }

            var isModelMode = windowManager.modItemWindow != null
                && windowManager.modItemWindow.isModelMode;

            placer.isModelEditMode = isModelMode;

            if (isModelMode && !_prevIsModelMode)
            {
                _userVisible = true;
            }
            _prevIsModelMode = isModelMode;

            var showWnd = isModelMode && _userVisible;

            if (showWnd && !isShowWnd)
            {
                _presetNamesDirty = true;
            }

            isShowWnd = showWnd;
            if (!showWnd || !isTabVisible || (_nameDialog?.root != null && _nameDialog.root != selectedModel))
            {
                _nameDialog = null;
            }
        }

        public override void OnLoad()
        {
            base.OnLoad();

            _userVisible = true;
        }

        public override void Close()
        {
            base.Close();

            _userVisible = false;
            _nameDialog = null;

            placer.isModelEditMode = false;
        }


        public override void OnChangedSceneLevel(Scene scene, LoadSceneMode sceneMode)
        {
            _collapsed.Clear();
            _lastSelection = null;
            _lastParent = null;
            _nameDialog = null;
            selectedModel = null;
        }

        public override void OnGUI()
        {
            base.OnGUI();
            _nameDialog?.Draw();
        }

        protected override void DrawContent()
        {
            _rootView.ResetLayout();

            DrawMainContent();

            ComboBoxPopupWindow.instance.ProcessFocus(_rootView, this);
        }

        private void DrawMainContent()
        {
            var view = _contentView;
            view.ResetLayout();
            view.SetEnabled(!ComboBoxPopupWindow.instance.IsOpenFor(this));

            DrawTabRow(view);

            if (_tabType == TabType.操作)
            {
                DrawDirectoryActions(view);
                DrawModelList(view);

                view.DrawHorizontalLine();

                DrawGizmoRow(view);
                DrawGizmoTargetRow(view);
                DrawTransform(view);

                view.currentPos.y = view.viewRect.height - view.padding.y * 2 - ROW_HEIGHT;
                view.BeginHorizontal();
                if (view.DrawButton("コピー", 80, ROW_HEIGHT, selectedModel != null,
                    tooltip: "子孫を含めて同じ位置にコピー"))
                {
                    if (placer.CopyModel(selectedModel) != null)
                        modItemManager.UpdateModelItems();
                    else
                        DialogPopupWindow.ShowDialog("モデルをコピーできませんでした。");
                }
                if (view.DrawButton("テンプレートに登録", -1, ROW_HEIGHT,
                    placer.HasChildren(selectedModel), tooltip: "子モデルを持つ親を選択して、一式を登録"))
                {
                    OpenNameDialog(ModelNameDialog.Purpose.Template, selectedModel);
                }
                view.EndLayout();
            }
            else
            {
                DrawPreset(view);
            }
        }

        private readonly static int TAB_WIDTH = 80;

        private readonly static int RESET_BUTTON_WIDTH = 60;

        internal static void DrawModelAction(GUIView view)
        {
            var model = placer.selectedModel;
            if (view.DrawButton("モデル再読込", 100, ROW_HEIGHT, placer.CanReloadModel(model)))
            {
                placer.ReloadModel(model);
            }
        }

        private void DrawTabRow(GUIView view)
        {
            view.BeginHorizontal();
            {
                _tabType = view.DrawTabs(_tabType, TAB_WIDTH, ROW_HEIGHT);

                if (_tabType == TabType.操作)
                {
                    DrawModelAction(view);
                }

                view.currentPos.x = view.viewRect.width - view.padding.x * 2
                    - RESET_BUTTON_WIDTH - (BUTTON_WIDTH + view.margin) * 2;

                if (view.DrawTextureButton(PluginInfo.UndoIconTexture, BUTTON_WIDTH, ROW_HEIGHT, 4f,
                    enabled: placer.history.undoStack.canUndo, tooltip: "元に戻す"))
                {
                    placer.history.Undo();
                }

                if (view.DrawTextureButton(PluginInfo.RedoIconTexture, BUTTON_WIDTH, ROW_HEIGHT, 4f,
                    enabled: placer.history.undoStack.canRedo, tooltip: "やり直す"))
                {
                    placer.history.Redo();
                }

                DrawResetButton(view);
            }
            view.EndLayout();

            // GUIView.DrawTabs は単独行では末尾に AddSpace(5) を入れるが、横並びでは x 方向に入るため縦に入れ直す
            view.AddSpace(5);
        }

        private void DrawResetButton(GUIView view)
        {
            if (!view.DrawButton("リセット", RESET_BUTTON_WIDTH, ROW_HEIGHT, placer.modelCount > 0))
            {
                return;
            }

            DialogPopupWindow.ShowConfirmDialog(
                "配置したモデルを全て削除します。\nよろしいですか?",
                () =>
                {
                    placer.DeleteAll();
                    modItemManager.UpdateModelItems();
                });
        }

        private void DrawPreset(GUIView view)
        {
            if (_presetNamesDirty)
            {
                _presetNamesDirty = false;
                _presetNames = placer.GetPresetNames();
            }

            view.BeginHorizontal();
            {
                view.DrawLabel("名前", LABEL_WIDTH, ROW_HEIGHT, style: GUIView.gsLabelRight);

                view.DrawTextField(new GUIView.TextFieldOption
                {
                    value = _presetName,
                    width = 200,
                    hiddenButton = true,
                    onChanged = value => _presetName = value,
                });

                if (view.DrawButton("保存", 50, ROW_HEIGHT, enabled: _presetName.Trim().Length > 0))
                {
                    placer.SavePreset(_presetName);
                    _presetNamesDirty = true;
                }
            }
            view.EndLayout();

            view.DrawHorizontalLine();

            view.DrawLabel("「既定」で選んだプリセットを起動時に読み込みます", -1, ROW_HEIGHT);

            // 高さ -1 は残りすべて
            view.BeginScrollView(-1, -1, GUIView.AutoScrollViewRect, false, true);

            if (_presetNames.Count == 0)
            {
                view.DrawLabel("プリセットがありません", -1, ROW_HEIGHT);
            }

            foreach (var name in _presetNames)
            {
                var isStartup = name == config.startupPresetName;

                view.BeginHorizontal();
                {
                    if (view.DrawButton(name, view.viewRect.width - 120, ROW_HEIGHT))
                    {
                        placer.LoadPreset(name);
                        modItemManager.UpdateModelItems();
                        _presetName = name;
                    }

                    if (view.DrawButton("既定", 50, ROW_HEIGHT, true, isStartup ? GUIView.option.accentColor : (Color?)null))
                    {
                        config.startupPresetName = isStartup ? "" : name;
                        config.dirty = true;
                    }

                    if (view.DrawButton("削除", 50, ROW_HEIGHT))
                    {
                        placer.DeletePreset(name);
                        if (isStartup)
                        {
                            config.startupPresetName = "";
                            config.dirty = true;
                        }
                        _presetNamesDirty = true;
                    }
                }
                view.EndLayout();

                if (_presetNamesDirty)
                {
                    break;
                }
            }

            view.EndScrollView();
        }

        private void OpenNameDialog(ModelNameDialog.Purpose purpose, StudioModelStatWrapper model)
        {
            _nameDialog = new ModelNameDialog(purpose, model, () => _nameDialog = null);
        }

        private void DrawDirectoryActions(GUIView view)
        {
            var model = selectedModel;
            view.BeginHorizontal();
            if (view.DrawTextureButton(PluginInfo.AddFolderIconTexture, BUTTON_WIDTH, ROW_HEIGHT, 2f,
                tooltip: "最上位にディレクトリを追加"))
                OpenNameDialog(ModelNameDialog.Purpose.CreateDirectory, null);
            if (view.DrawTextureButton(PluginInfo.AddChildFolderIconTexture, BUTTON_WIDTH, ROW_HEIGHT, 2f,
                model != null, tooltip: "選択中の項目に子ディレクトリを追加"))
                OpenNameDialog(ModelNameDialog.Purpose.CreateDirectory, model);
            if (view.DrawButton("名前変更", 70, ROW_HEIGHT, model?.isDirectory == true))
                OpenNameDialog(ModelNameDialog.Purpose.RenameDirectory, model);
            if (view.DrawButton("最上位へ", 70, ROW_HEIGHT, placer.GetParentModel(model) != null))
                placer.Attach(model, null, null);
            view.currentPos.x = view.viewRect.width - view.padding.x * 2 - BUTTON_WIDTH * 2 - view.margin;
            if (view.DrawTextureButton(PluginInfo.ExpandAllIconTexture, BUTTON_WIDTH, ROW_HEIGHT, 2f,
                _collapsed.Count > 0, tooltip: "すべて展開"))
                _collapsed.Clear();
            if (view.DrawTextureButton(PluginInfo.CollapseAllIconTexture, BUTTON_WIDTH, ROW_HEIGHT, 2f,
                placer.modelCount > 1, tooltip: "すべて折りたたむ"))
                CollapseAll();
            view.EndLayout();
        }

        private void CollapseAll()
        {
            foreach (var model in placer.modelList)
            {
                var parent = placer.GetParentModel(model);
                if (parent != null) _collapsed.Add(parent);
            }
            var root = selectedModel;
            while (placer.GetParentModel(root) is StudioModelStatWrapper parentModel)
                root = parentModel;
            selectedModel = root;
        }

        private float GetModelListHeight(GUIView view)
        {
            var bottomHeight = HORIZONTAL_LINE_HEIGHT + view.margin
                + (ROW_HEIGHT + view.margin) * BOTTOM_ROW_COUNT;

            var height = view.viewRect.height - view.currentPos.y
                - view.padding.y * 2 - view.margin - bottomHeight;

            return Mathf.Max(height, MIN_MODEL_LIST_HEIGHT);
        }

        private static GUIStyle _foldLabel;

        private static bool DrawFoldButton(Rect rect, bool collapsed)
        {
            var clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            if (Event.current.type == EventType.Repaint)
            {
                var hovered = rect.Contains(Event.current.mousePosition);
                var background = hovered ? new Color(0.02f, 0.48f, 0.55f) : new Color(0f, 0.34f, 0.41f);
                FillRect(rect, new Color(0.4f, 0.9f, 1f));
                FillRect(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2), background);
                _foldLabel ??= new GUIStyle(GUIView.gsLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                    fontSize = 13,
                    normal = { textColor = Color.white },
                };
                GUI.Label(rect, collapsed ? "+" : "−", _foldLabel);
            }
            return clicked;
        }

        private static void FillRect(Rect rect, Color color)
        {
            var saved = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, GUIView.texWhite);
            GUI.color = saved;
        }

        private static void DrawBranch(Rect button, float indent, float height, bool hasChildren)
        {
            var x = button.center.x - indent;
            var y = button.center.y;
            var top = y - height + button.height / 2f;
            var width = (hasChildren ? button.x - 2 : button.xMax + 2) - x;
            var shadow = new Color(0f, 0.08f, 0.12f, 0.85f);
            var line = new Color(0.52f, 0.92f, 1f);
            FillRect(new Rect(x - 2, top, 4, y - top + 2), shadow);
            FillRect(new Rect(x, y - 2, width, 4), shadow);
            FillRect(new Rect(x - 1, top, 2, y - top + 1), line);
            FillRect(new Rect(x, y - 1, width - 1, 2), line);
        }

        private void ToggleChildren(StudioModelStatWrapper model)
        {
            if (_collapsed.Remove(model)) return;
            _collapsed.Add(model);
            for (var parent = placer.GetParentModel(selectedModel); parent != null; parent = placer.GetParentModel(parent))
            {
                if (parent == model)
                {
                    selectedModel = model;
                    break;
                }
            }
        }

        private void DrawModelList(GUIView view)
        {
            _collapsed.RemoveWhere(model => (model.obj as GameObject) == null);
            var currentParent = placer.GetParentModel(selectedModel);
            var selectionChanged = _lastSelection != selectedModel || _lastParent != currentParent;
            if (selectionChanged)
            {
                _lastSelection = selectedModel;
                _lastParent = currentParent;
                for (var parent = currentParent; parent != null; parent = placer.GetParentModel(parent))
                {
                    _collapsed.Remove(parent);
                }
            }
            var models = placer.GetModelRows(_collapsed);

            var listTop = view.currentPos.y;
            var listHeight = GetModelListHeight(view);
            if (selectionChanged && selectedModel?.isDirectory == true)
            {
                var index = models.FindIndex(row => row.model == selectedModel);
                var y = index * (MODEL_ROW_HEIGHT + view.margin);
                view.scrollPosition.y = Mathf.Clamp(view.scrollPosition.y, Mathf.Max(0, y + MODEL_ROW_HEIGHT - listHeight), y);
            }

            // BeginScrollView は padding を無視するため、padding.y を自前で足す
            view.currentPos.y += view.padding.y;

            var mouse = Event.current.mousePosition;
            var dragId = GUIUtility.GetControlID(FocusType.Passive);
            view.BeginScrollView(-1, listHeight, GUIView.AutoScrollViewRect, false, true);
            var inside = view.scrollViewRect.Contains(mouse);
            StudioModelStatWrapper target = null;
            var ev = Event.current;
            if (GUIUtility.hotControl != dragId) _dragSource = null;
            if (_dragSource != null && ev.type == EventType.MouseDrag && (mouse - _dragStart).sqrMagnitude > 16)
            {
                _dragging = true;
                ev.Use();
            }

            if (models.Count == 0)
            {
                view.DrawLabel("配置モデルがありません", -1, ROW_HEIGHT);
            }

            var rowWidth = view.viewRect.width - view.padding.x * 2;
            var nameWidth = rowWidth
                - (BUTTON_WIDTH + view.margin) * 3
                - (MODEL_ROW_HEIGHT + view.margin);

            const float indentStep = 28f;
            var maxDepth = Mathf.Max(1, Mathf.FloorToInt((nameWidth - 80f) / indentStep));
            for (var i = 0; i < models.Count; i++)
            {
                var (model, depth, parentIndex, hasChildren) = models[i];
                var selected = model == selectedModel;
                view.BeginHorizontal();
                {
                    var row = view.GetDrawRect(rowWidth, MODEL_ROW_HEIGHT);
                    if (inside && row.Contains(ev.mousePosition) && GUI.enabled && _dragSource != null)
                        target = model;
                    if (target == model && _dragging && model.isDirectory && placer.CanAttachToModel(_dragSource, model))
                        FillRect(row, new Color(0.05f, 0.55f, 0.45f, 0.8f));
                    else if (selected)
                    {
                        FillRect(row, new Color(0f, 0.2f, 0.26f, 0.75f));
                    }
                    var buttonOffsetY = (MODEL_ROW_HEIGHT - ROW_HEIGHT) * 0.5f;

                    view.currentPos.y += buttonOffsetY;
                    view.DrawToggle(model.visible, BUTTON_WIDTH, ROW_HEIGHT,
                        value => placer.SetVisible(model, value));
                    var indent = Mathf.Min(depth, maxDepth) * indentStep;
                    view.currentPos.x += indent;
                    var fold = view.GetDrawRect(BUTTON_WIDTH, ROW_HEIGHT);
                    if (parentIndex >= 0 && Event.current.type == EventType.Repaint)
                    {
                        var rows = depth > maxDepth ? 1 : i - parentIndex;
                        DrawBranch(fold, indentStep, rows * (MODEL_ROW_HEIGHT + view.margin), hasChildren);
                    }
                    if (hasChildren && DrawFoldButton(fold, _collapsed.Contains(model)))
                    {
                        ToggleChildren(model);
                    }
                    view.NextElement(fold);
                    view.currentPos.y -= buttonOffsetY;
                    var handle = view.GetDrawRect(nameWidth - indent + MODEL_ROW_HEIGHT + view.margin, MODEL_ROW_HEIGHT);
                    if (inside && GUI.enabled && ev.type == EventType.MouseDown && ev.button == 0 &&
                        handle.Contains(ev.mousePosition))
                    {
                        _dragSource = model;
                        _dragStart = mouse;
                        _dragging = false;
                        GUIUtility.hotControl = dragId;
                        ev.Use();
                    }
                    DrawModelThumb(view, model);

                    view.DrawLabel(modItemManager.GetModelDisplayName(model), nameWidth - indent, MODEL_ROW_HEIGHT,
                        textColor: selected ? GUIView.option.accentColor : model.isDirectory ? FolderColor : Color.white,
                        tooltip: model.isDirectory ? "ここにモデルやディレクトリをドラッグ" : null);

                    view.currentPos.y += buttonOffsetY;
                    var deleted = view.DrawButton("x", BUTTON_WIDTH, ROW_HEIGHT,
                        tooltip: hasChildren ? "子孫を含めて削除" : "削除");
                    view.currentPos.y -= buttonOffsetY;

                    if (deleted)
                    {
                        placer.DeleteModel(model);
                        modItemManager.UpdateModelItems();
                    }
                }
                view.EndLayout();
            }

            view.EndScrollView();

            if (ev.type == EventType.MouseUp && GUIUtility.hotControl == dragId && ev.button == 0)
            {
                GUIUtility.hotControl = 0;
                ev.Use();
                if (_dragging && target?.isDirectory == true && placer.GetParentModel(_dragSource) != target &&
                    placer.CanAttachToModel(_dragSource, target))
                {
                    placer.AttachToModelFromUI(_dragSource, target);
                    _collapsed.Remove(target);
                    selectedModel = _dragSource;
                }
                else if (!_dragging && target != null && target == _dragSource)
                    ClickModel(target);
                _dragSource = null;
                _dragging = false;
            }

            // EndScrollView は currentPos を絶対座標で書き戻すため、一覧の直下へ戻す
            view.currentPos.y = listTop + listHeight + view.margin;
        }

        private void ClickModel(StudioModelStatWrapper model)
        {
            if (_modelClick.TryConsume(model))
            {
                selectedModel = model;
                placer.FocusModel(model);
                return;
            }
            selectedModel = selectedModel == model ? null : model;
        }

        private static readonly Color FolderColor = new Color(1f, 0.82f, 0.4f);

        private void DrawModelThumb(GUIView view, StudioModelStatWrapper model)
        {
            if (model.isDirectory)
            {
                var rect = view.GetDrawRect(MODEL_ROW_HEIGHT, MODEL_ROW_HEIGHT);
                if (Event.current.type == EventType.Repaint && !view.IsOutOfScrollView(rect))
                {
                    FillRect(new Rect(rect.x + 5, rect.y + 8, 11, 5), FolderColor);
                    FillRect(new Rect(rect.x + 5, rect.y + 11, 26, 17), new Color(0.8f, 0.53f, 0.18f));
                    FillRect(new Rect(rect.x + 5, rect.y + 14, 26, 14), FolderColor);
                }
                view.NextElement(rect);
                return;
            }
            var thumb = modItemManager.GetModelThum(model);
            if (thumb == null)
            {
                view.DrawEmpty(MODEL_ROW_HEIGHT, MODEL_ROW_HEIGHT);
                return;
            }

            view.DrawTexture(thumb, MODEL_ROW_HEIGHT, MODEL_ROW_HEIGHT, Color.white);
        }

        private void DrawGizmoRow(GUIView view)
        {
            var rowTop = view.currentPos.y;
            GizmoToolRowDrawer.Draw(view, new GizmoToolRowOption
            {
                labelWidth = LABEL_WIDTH,
                height = ROW_HEIGHT,
                labelStyle = GUIView.gsLabelRight,
                getTool = () => SelfModelPlacer.ToGizmoTool(placer.dragType),
                setTool = tool => placer.dragType = SelfModelPlacer.FromGizmoTool(tool),
                getUseLocalSpace = () => placer.useLocalSpace,
                setUseLocalSpace = value => placer.useLocalSpace = value,
            });

            view.currentPos = new Vector2(view.viewRect.width - view.padding.x * 2 - BUTTON_WIDTH, rowTop);
            var model = selectedModel;
            if (view.DrawTextureButton(PluginInfo.FocusIconTexture, BUTTON_WIDTH, ROW_HEIGHT, 4f,
                enabled: model != null && FreeCameraManager.instance.isActive, tooltip: "選択モデルにフォーカス"))
            {
                placer.FocusModel(model);
            }
        }

        private void DrawGizmoTargetRow(GUIView view)
        {
            var rowTop = view.currentPos.y;
            var placer = SelfModelPlacer.instance;

            GizmoTargetRowDrawer.Draw(view, new GizmoTargetRowOption
            {
                labelWidth = LABEL_WIDTH,
                height = ROW_HEIGHT,
                labelStyle = GUIView.gsLabelRight,
                getTargetType = () => placer.gizmoTargetType,
                setTargetType = value => placer.gizmoTargetType = value,
            });
            view.currentPos = new Vector2(view.viewRect.width - view.padding.x * 2 - 80, rowTop);
            view.DrawToggle("スナップ", config.modelSnap, 80, ROW_HEIGHT, value =>
            {
                config.modelSnap = value;
                config.dirty = true;
            }, "仮配置・移動時に周囲のコリジョンに合わせる");
        }

        private void DrawTransform(GUIView view)
        {
            var model = selectedModel;
            var go = model?.obj as GameObject;
            if (go == null)
            {
                view.DrawLabel("モデルを選択してください", -1, ROW_HEIGHT);
                return;
            }

            ModelTransformRowDrawer.Draw(view, model, go, LABEL_WIDTH, ROW_HEIGHT,
                labelStyle: GUIView.gsLabelRight);

            _maidAttachRowDrawer.Draw(view, model, "親メイド", LABEL_WIDTH, ROW_HEIGHT, GUIView.gsLabelRight);
            _parentRowDrawer.Draw(view, model, "親モデル", LABEL_WIDTH, ROW_HEIGHT, GUIView.gsLabelRight);
            if (model.isDirectory) return;
            DrawLayerRow(view, model);

            view.BeginHorizontal();
            {
                view.DrawLabel("設定", LABEL_WIDTH, ROW_HEIGHT, style: GUIView.gsLabelRight);
                view.DrawToggle("コリジョン", model.collisionEnabled, 100, ROW_HEIGHT,
                    value => model.collisionEnabled = value, "このモデルの当たり判定を有効にする");
                if (model.hasSky)
                {
                    view.DrawToggle("スカイドーム", model.skyVisible, 110, ROW_HEIGHT,
                        value => model.skyVisible = value, "背景の空・雲・太陽・月を表示");
                }
            }
            view.EndLayout();
        }

        private void DrawLayerRow(GUIView view, StudioModelStatWrapper model)
        {
            ModelLayerRowDrawer.Draw(view, new ModelLayerRowOption
            {
                labelWidth = LABEL_WIDTH,
                height = ROW_HEIGHT,
                labelStyle = GUIView.gsLabelRight,
                getLayerType = () => placer.GetLayerType(model),
                setLayerType = value => placer.SetLayerType(model, value),
            });
        }
    }
}
