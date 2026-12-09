using COM3D2.MotionTimelineEditor;
using CrcMove;
using CrcMove.Controller;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// ウィンドウとギズモと選択の光らせ方を束ね、表示中にゲーム側の入力がウィンドウの裏やギズモの操作に抜けないようにする。
    /// ウィンドウを閉じる (OnPluginDisable) と、自分が止めた入力を戻し、自分が外したカーソルのロックは移動モードが続いている場合に掛け直す
    /// </summary>
    internal sealed class WindowManager : WindowManagerBase
    {
        private readonly PlacementManager _placements;
        private readonly ModLibrary _library;
        private readonly PresetStore _presets;
        private readonly PluginConfigStore _config;

        private CameraMain _inputDisabledCamera;
        private EventSystem _disabledEventSystem;
        private bool _isCameraPressInProgress;
        private bool _isCameraDragFromOutside;
        private CameraMain _cursorUnlockedCamera;
        private bool _clickToRotateBeforeUnlock;
        private bool _focusInWindow;
        private KeyBind _moveKey;
        private KeyBind _rotateKey;
        private KeyBind _scaleKey;

        public ExplorerWindow MainWindow { get; private set; }
        public GizmoDriver Gizmo { get; private set; }
        public SelectionHighlight Highlight { get; private set; }
        public bool IsMouseOverWindow { get; private set; }
        /// <summary>このウィンドウの入力欄にキーボードのフォーカスがある</summary>
        public bool IsTyping => _focusInWindow && GUIUtility.keyboardControl != 0;

        public WindowManager(PlacementManager placements, ModLibrary library, PresetStore presets, PluginConfigStore config)
        {
            _placements = placements;
            _library = library;
            _presets = presets;
            _config = config;
        }

        public override void Init()
        {
            base.Init();
            var config = _config.Config;
            _moveKey = new KeyBind(config.gizmoMoveKey);
            _rotateKey = new KeyBind(config.gizmoRotateKey);
            _scaleKey = new KeyBind(config.gizmoScaleKey);
            Gizmo = new GizmoDriver(_placements) { Visibility = config.gizmoVisibility };
            Highlight = new SelectionHighlight(_placements);
            MainWindow = new ExplorerWindow(_placements, _library, _presets, _config, Gizmo);
            AddWindow(MainWindow);
            AddWindow(ComboBoxPopupWindow.instance);
        }

        public override void OnPluginEnable()
        {
            base.OnPluginEnable();
            Gizmo.Enabled = true;
            Highlight.Enabled = true;
        }

        protected override void OnAfterUpdate()
        {
            IsMouseOverWindow = false;
            foreach (var window in windows)
            {
                if (window.isShowWnd && MTEUtils.IsMouseOverWindowRect(window.windowRect))
                {
                    IsMouseOverWindow = true;
                    break;
                }
            }
            UpdateTextFocus();
            UpdateGizmoKeys();
            Gizmo.Update(IsMouseOverWindow);
            Highlight.Update();
            UpdateInputBlock();
            UpdateFieldCursor(MainWindow.isShowWnd);
        }

        protected override void OnBeforeCloseWindows()
        {
            Gizmo.Enabled = false;
            Highlight.Enabled = false;
            ReleaseTextFocus();
            RestoreInputBlock();
            UpdateFieldCursor(false);
        }

        public override void OnChangedSceneLevel(Scene scene, LoadSceneMode sceneMode)
        {
            Gizmo.EndDrag();
            RestoreInputBlock();
            UpdateFieldCursor(false);

            base.OnChangedSceneLevel(scene, sceneMode);
        }

        public void Dispose()
        {
            Gizmo.Dispose();
            Highlight.Dispose();
            MainWindow.Dispose();
        }

        /// <summary>
        /// ウィンドウの中を押したら、ウィンドウがキーボードのフォーカスを持ったとみなす。外を押したら、ウィンドウの入力欄からフォーカスを外す。
        /// 外さないと、ゲームの操作 (WASD など) で打ったキーが入力欄にも入る。Enter でも入力欄から抜ける
        /// </summary>
        private void UpdateTextFocus()
        {
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                if (!IsMouseOverWindow)
                    ReleaseTextFocus();
                _focusInWindow = IsMouseOverWindow;
            }
            else if (IsTyping && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                GUIUtility.keyboardControl = 0;
            }
        }

        private void ReleaseTextFocus()
        {
            if (IsTyping)
                GUIUtility.keyboardControl = 0;
            _focusInWindow = false;
        }

        private void UpdateGizmoKeys()
        {
            if (IsTyping || Gizmo.IsDragging || _placements.SelectedId == 0)
                return;
            if (_moveKey.GetKeyDown())
                Gizmo.Tool = GizmoTool.Move;
            else if (_rotateKey.GetKeyDown())
                Gizmo.Tool = GizmoTool.Rotate;
            else if (_scaleKey.GetKeyDown())
                Gizmo.Tool = GizmoTool.Scale;
        }

        /// <summary>
        /// フィールドの移動中はゲームがカーソルをロックして隠すので、ウィンドウの表示中だけ外して操作できるようにする。
        /// 外し方と掛け直し方は、ゲームの F1 キー（カーソルのロックの切り替え）と同じ
        /// </summary>
        private void UpdateFieldCursor(bool isWindowShown)
        {
            var isUnlockedByPlugin = _cursorUnlockedCamera != null;
            var action = FieldCursorRule.Decide(
                isWindowShown, Cursor.lockState == CursorLockMode.Locked, IsFieldMoveMode(), isUnlockedByPlugin);

            if (action == FieldCursorRule.Action.Unlock)
            {
                var mainCamera = GameMain.MainCamera;
                if (mainCamera == null)
                    return;
                if (mainCamera != _cursorUnlockedCamera)
                {
                    if (isUnlockedByPlugin)
                        _cursorUnlockedCamera.clickToRotate = _clickToRotateBeforeUnlock;
                    _clickToRotateBeforeUnlock = mainCamera.clickToRotate;
                }
                Cursor.lockState = CursorLockMode.None;
                mainCamera.clickToRotate = true;
                _cursorUnlockedCamera = mainCamera;
                return;
            }

            if (isWindowShown)
                return;

            if (action == FieldCursorRule.Action.Relock)
                Cursor.lockState = CursorLockMode.Locked;
            if (isUnlockedByPlugin)
                _cursorUnlockedCamera.clickToRotate = _clickToRotateBeforeUnlock;
            _cursorUnlockedCamera = null;
        }

        private static bool IsFieldMoveMode()
        {
            var controller = PlayerMoveController.Instance;
            return controller != null
                && controller.playerInput != null
                && controller.playerInput.currentMode == PlayerInput.Mode.Move;
        }

        /// <summary>
        /// ウィンドウ上にカーソルがある間と、ギズモを掴んでいる間は、ゲーム側のマウス入力を止める。
        /// 止めないと右クリックや左ドラッグでカメラが動き、ウィンドウの裏に隠れたゲーム UI のボタンまで押される
        /// </summary>
        private void UpdateInputBlock()
        {
            UpdateCameraDragFromOutside(IsMouseOverWindow);

            var block = (IsMouseOverWindow && !_isCameraDragFromOutside) || Gizmo.IsDragging;
            UpdateCameraControl(block);
            UpdateUIInput(block);
        }

        /// <summary>
        /// ウィンドウ外で押し始めたドラッグは、途中でカーソルがウィンドウ内へ入ってもカメラ操作を続けさせる。
        /// 判定は押下フレームのカーソル位置だけで行い、以降はボタンをすべて離すまで維持する
        /// </summary>
        private void UpdateCameraDragFromOutside(bool isMouseOverWindow)
        {
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2))
            {
                _isCameraPressInProgress = false;
                _isCameraDragFromOutside = false;
                return;
            }

            if (_isCameraPressInProgress)
                return;
            _isCameraPressInProgress = true;
            _isCameraDragFromOutside = !isMouseOverWindow;
        }

        private void UpdateCameraControl(bool shouldBlock)
        {
            if (!shouldBlock)
            {
                RestoreCameraControl();
                return;
            }

            var mainCamera = GameMain.MainCamera;
            if (mainCamera == _inputDisabledCamera)
            {
                if (mainCamera != null)
                    mainCamera.inputEnabled = false;
                return;
            }

            RestoreCameraControl();
            if (mainCamera != null && mainCamera.inputEnabled)
            {
                mainCamera.inputEnabled = false;
                _inputDisabledCamera = mainCamera;
            }
        }

        private void RestoreCameraControl()
        {
            if (_inputDisabledCamera != null)
                _inputDisabledCamera.inputEnabled = true;
            _inputDisabledCamera = null;
        }

        /// <summary>
        /// ゲーム UI（uGUI）のイベント処理を止める。EventSystem はゲーム本体も入力の遮断に使いうるので、自分が止めたものだけを戻す
        /// </summary>
        private void UpdateUIInput(bool shouldBlock)
        {
            if (!shouldBlock)
            {
                RestoreUIInput();
                return;
            }

            if (_disabledEventSystem != null)
                return;

            var eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.enabled)
            {
                eventSystem.enabled = false;
                _disabledEventSystem = eventSystem;
            }
        }

        private void RestoreUIInput()
        {
            if (_disabledEventSystem != null)
                _disabledEventSystem.enabled = true;
            _disabledEventSystem = null;
        }

        private void RestoreInputBlock()
        {
            RestoreCameraControl();
            RestoreUIInput();
            _isCameraPressInProgress = false;
            _isCameraDragFromOutside = false;
        }
    }
}
