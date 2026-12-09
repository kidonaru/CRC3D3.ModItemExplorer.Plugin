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

        /// <summary>
        /// 自プラグインのウィンドウ上にカーソルがあるか（UpdateInputBlock が毎フレーム更新）。
        /// 窓上の押下を掴み判定から除外したい箇所（配置モデルギズモ等）で参照する
        /// </summary>
        public bool isMouseOverWindow => _isMouseOverWindow;

        private bool _isCameraPressInProgress = false;
        private bool _isCameraDragFromOutside = false;
        private bool _focusInWindow = false;

        /// <summary>自プラグインのウィンドウの入力欄にキーボードのフォーカスがあるか</summary>
        public bool isTyping => _focusInWindow && GUIUtility.keyboardControl != 0;

        /// <summary>
        /// カーソル位置以外の理由（サムネ撮影中など）でゲーム UI 入力を止めたいときに立てる。
        /// EventSystem.enabled を直接書き換えると毎フレームの UpdateUIInput と取り合いになるため、必ずこのフラグ経由にすること
        /// </summary>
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

            // コンボボックスのポップアップは他の窓より前面に出す必要があるため最後に登録する
            AddWindow(ComboBoxPopupWindow.instance);

            // モーダルダイアログはコンボのポップアップよりさらに前面に出す
            AddWindow(DialogPopupWindow.instance);
        }

        public override void Update()
        {
            // 窓の Update が倍率の変化を拾ってビューを組み直すため、それより前に入れる (同フレームの描画に間に合わせる)
            GUIScale.scale = GUIScale.ClampScale(ConfigManager.instance.config.uiScale);

            base.Update();
        }

        protected override void OnAfterUpdate()
        {
            UpdateInputBlock();
            UpdateFieldCursor(modItemWindow.isShowWnd);
        }

        /// <summary>
        /// ウィンドウ上にカーソルがある間はゲーム側のマウス入力を止める。
        /// 止めないと右クリック（履歴を戻る）や左ドラッグでカメラが動き、
        /// またウィンドウ裏に隠れたゲーム UI のボタンまで押されてしまう
        /// </summary>
        private void UpdateInputBlock()
        {
            var isMouseOverWindow = false;
            foreach (var window in windows)
            {
                // 非アクティブタブの窓は描かれていないので入力ブロックの根拠にしない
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

            // ウィンドウ外から始まったドラッグを逃がすのはカメラ操作だけ。
            // UI 入力は誤操作防止を優先し、カーソルがウィンドウに乗った時点で従来どおり塞ぐ。
            // CRC のカメラは左ドラッグで回るので、ギズモを掴んでいる間も止める
            var isGizmoDragging = ModelGizmoManager.instance.isDragging;
            UpdateCameraControl((isMouseOverWindow && !_isCameraDragFromOutside) || isGizmoDragging);
            UpdateUIInput(isMouseOverWindow || isExternalUIInputBlocked || isGizmoDragging);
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
            {
                return;
            }
            _isCameraPressInProgress = true;

            _isCameraDragFromOutside = !isMouseOverWindow;
        }

        /// <summary>
        /// 入力欄のフォーカスが自プラグインのウィンドウのものかを、最後に押した場所で決める。
        /// ウィンドウの外を押したら入力欄のフォーカスを外す
        /// </summary>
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
                // 自分が無効化する前から無効なら他プラグイン等の管理下なので触らない（復帰時に誤って有効化しないため）。
                // 無効化後に外部から有効へ戻された場合は毎フレーム無効化し直す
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

        /// <summary>
        /// ゲーム UI（uGUI）のイベント処理を止める。
        /// EventSystem は止めると EventSystem.current から外れるので、止めたものを覚えて戻す。
        /// カメラ操作と同様に「自分が無効化したときだけ戻す」ガードを入れている
        /// </summary>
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

        /// <summary>
        /// フィールドの移動中にゲームがロックして隠すカーソルを、ウィンドウの表示中だけ出す。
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