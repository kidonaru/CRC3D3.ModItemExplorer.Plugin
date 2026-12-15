using COM3D2.MotionTimelineEditor;
using CrcMove;
using CrcMove.Controller;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class WindowManager : WindowManagerBase
    {
        public ModItemWindow modItemWindow = null;
        public ModelOperationWindow modelOperationWindow = null;

        private bool _isCameraControlDisabled = false;
        private EventSystem _disabledEventSystem = null;
        private CameraMain _cursorUnlockedCamera = null;
        private bool _clickToRotateBeforeUnlock = false;
        private bool _isMouseOverWindow = false;

        /// <summary>自プラグインのウィンドウ上にカーソルがあるか</summary>
        public bool isMouseOverWindow => _isMouseOverWindow;

        private bool _isCameraPressInProgress = false;
        private bool _isCameraDragFromOutside = false;

        /// <summary>今押しているマウスのボタンを、自プラグインのウィンドウの外で押し始めたか</summary>
        public bool isCameraDragFromOutside => _isCameraDragFromOutside;

        private bool _focusInWindow = false;

        /// <summary>自プラグインのウィンドウの入力欄にキーボードのフォーカスがあるか</summary>
        public bool isTyping => modelOperationWindow?.isRegisteringTemplate == true
            || (_focusInWindow && GUIUtility.keyboardControl != 0);

        /// <summary>カーソルの位置と別にゲーム UI の入力を止める。EventSystem.enabled を直接書き換えず、これを立てる</summary>
        public bool isExternalUIInputBlocked { get; set; }

        private static WindowManager _instance = null;
        public static WindowManager instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new WindowManager();
                }
                return _instance;
            }
        }

        private WindowManager()
        {
        }

        public override void Init()
        {
            base.Init();

            modItemWindow = new ModItemWindow();
            AddWindow(modItemWindow);

            modelOperationWindow = new ModelOperationWindow();
            AddWindow(modelOperationWindow);

            // 各ポップアップは描くときに BringWindowToFront するので、後に登録した窓が前面になる
            AddWindow(ComboBoxPopupWindow.instance);

            AddWindow(DialogPopupWindow.instance);
        }

        public override void Update()
        {
            // 窓の Update が倍率の変化を拾うので、その前に設定する
            GUIScale.scale = GUIScale.ClampScale(ConfigManager.instance.config.uiScale);

            base.Update();
        }

        protected override void OnAfterUpdate()
        {
            UpdateInputBlock();
            UpdateFieldCursor(modItemWindow.isShowWnd);
        }

        private void UpdateInputBlock()
        {
            var isMouseOverWindow = modelOperationWindow.isRegisteringTemplate;
            foreach (var window in windows)
            {
                var tabWindow = window as ITabVisibleWindow;
                if (tabWindow != null && !tabWindow.isTabVisible)
                {
                    continue;
                }

                if (window.isShowWnd && MTEUtils.IsMouseOverWindowRect(window.windowRect))
                {
                    isMouseOverWindow = true;
                    break;
                }
            }

            _isMouseOverWindow = isMouseOverWindow;

            UpdateTextFocus(isMouseOverWindow);
            UpdateCameraDragFromOutside(isMouseOverWindow);

            var isGizmoDragging = ModelGizmoManager.instance.isDragging;
            UpdateCameraControl((isMouseOverWindow && !_isCameraDragFromOutside) || isGizmoDragging);
            UpdateUIInput(isMouseOverWindow || isExternalUIInputBlocked || isGizmoDragging || FreeCameraManager.instance.pickingDestination);
        }

        private void UpdateCameraDragFromOutside(bool isMouseOverWindow)
        {
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2))
            {
                _isCameraPressInProgress = false;
                _isCameraDragFromOutside = false;
                return;
            }

            if (_isCameraPressInProgress)
            {
                return;
            }
            _isCameraPressInProgress = true;

            _isCameraDragFromOutside = !isMouseOverWindow;
        }

        private void UpdateTextFocus(bool isMouseOverWindow)
        {
            if (!Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
            {
                return;
            }

            if (!isMouseOverWindow)
            {
                ReleaseTextFocus();
            }
            _focusInWindow = isMouseOverWindow;
        }

        private void ReleaseTextFocus()
        {
            if (isTyping)
            {
                GUIUtility.keyboardControl = 0;
            }
            _focusInWindow = false;
        }

        private void UpdateCameraControl(bool shouldBlock)
        {
            var mainCamera = GameMain.MainCamera;
            if (mainCamera == null)
            {
                return;
            }

            if (shouldBlock)
            {
                if (_isCameraControlDisabled || mainCamera.inputEnabled)
                {
                    mainCamera.inputEnabled = false;
                    _isCameraControlDisabled = true;
                }
            }
            else if (_isCameraControlDisabled)
            {
                mainCamera.inputEnabled = true;
                _isCameraControlDisabled = false;
            }
        }

        /// <summary>EventSystem は無効にすると EventSystem.current から外れるので、無効にしたものを覚えて戻す</summary>
        private void UpdateUIInput(bool shouldBlock)
        {
            if (shouldBlock)
            {
                var eventSystem = _disabledEventSystem != null ? _disabledEventSystem : EventSystem.current;
                if (eventSystem != null && (_disabledEventSystem != null || eventSystem.enabled))
                {
                    eventSystem.enabled = false;
                    _disabledEventSystem = eventSystem;
                }
            }
            else if (_disabledEventSystem != null)
            {
                _disabledEventSystem.enabled = true;
                _disabledEventSystem = null;
            }
        }

        /// <summary>ウィンドウの表示中だけ、フィールドの移動でゲームがロックするカーソルを外す。ゲームの F1 キーと同じく clickToRotate も切り替える</summary>
        private void UpdateFieldCursor(bool isWindowShown)
        {
            var isUnlockedByPlugin = _cursorUnlockedCamera != null;
            var action = FieldCursorRule.Decide(
                isWindowShown, Cursor.lockState == CursorLockMode.Locked, IsFieldMoveMode(), isUnlockedByPlugin);

            if (action == FieldCursorRule.Action.Unlock)
            {
                var mainCamera = GameMain.MainCamera;
                if (mainCamera == null)
                {
                    return;
                }
                if (mainCamera != _cursorUnlockedCamera)
                {
                    if (isUnlockedByPlugin)
                    {
                        _cursorUnlockedCamera.clickToRotate = _clickToRotateBeforeUnlock;
                    }
                    _clickToRotateBeforeUnlock = mainCamera.clickToRotate;
                }
                Cursor.lockState = CursorLockMode.None;
                mainCamera.clickToRotate = true;
                _cursorUnlockedCamera = mainCamera;
                return;
            }

            if (isWindowShown)
            {
                return;
            }

            if (action == FieldCursorRule.Action.Relock)
            {
                Cursor.lockState = CursorLockMode.Locked;
            }
            if (isUnlockedByPlugin)
            {
                _cursorUnlockedCamera.clickToRotate = _clickToRotateBeforeUnlock;
            }
            _cursorUnlockedCamera = null;
        }

        private static bool IsFieldMoveMode()
        {
            var controller = PlayerMoveController.Instance;
            return controller != null
                && controller.playerInput != null
                && controller.playerInput.currentMode == PlayerInput.Mode.Move;
        }

        private void RestoreInputBlock()
        {
            isExternalUIInputBlocked = false;
            ReleaseTextFocus();

            if (_isCameraControlDisabled)
            {
                _isCameraControlDisabled = false;

                var mainCamera = GameMain.MainCamera;
                if (mainCamera != null)
                {
                    mainCamera.inputEnabled = true;
                }
            }

            if (_disabledEventSystem != null)
            {
                _disabledEventSystem.enabled = true;
                _disabledEventSystem = null;
            }

            _isCameraPressInProgress = false;
            _isCameraDragFromOutside = false;
        }

        protected override void OnBeforeCloseWindows()
        {
            RestoreInputBlock();
            UpdateFieldCursor(false);
        }

        public override void OnChangedSceneLevel(Scene scene, LoadSceneMode sceneMode)
        {
            RestoreInputBlock();
            UpdateFieldCursor(false);

            base.OnChangedSceneLevel(scene, sceneMode);
        }
    }
}
