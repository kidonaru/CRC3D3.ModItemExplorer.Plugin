using UnityEngine;
using UnityEngine.SceneManagement;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// ゲームのカメラを Free にして自由に飛ばし、抜けるときに入る前の位置と向きへ戻して Target に戻す
    /// </summary>
    public class FreeCameraManager : ManagerBase
    {
        private sealed class Session
        {
            public CameraMain camera;
            public Vector3 savedPosition;
            public Quaternion savedRotation;
            public FreeCameraPose pose;
        }

        private Session _session = null;

        public bool isActive => _session != null;

        public bool canToggle => isActive || CanEnter(GameMain.MainCamera);

        private static Config config => ConfigManager.instance.config;
        private static WindowManager windowManager => WindowManager.instance;

        private static FreeCameraManager _instance = null;
        public static FreeCameraManager instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new FreeCameraManager();
                }
                return _instance;
            }
        }

        private FreeCameraManager()
        {
        }

        public void Toggle()
        {
            if (isActive)
            {
                Exit();
            }
            else
            {
                Enter();
            }
        }

        /// <summary>ゲームが既に Free にしているカメラは奪わない</summary>
        private static bool CanEnter(CameraMain camera)
        {
            return camera != null && camera.cameraType == CameraMain.CameraType.Target;
        }

        private void Enter()
        {
            var camera = GameMain.MainCamera;
            if (!CanEnter(camera))
            {
                return;
            }

            var transform = camera.transform;
            _session = new Session
            {
                camera = camera,
                savedPosition = transform.position,
                savedRotation = transform.rotation,
                pose = FreeCameraMotion.PoseFrom(transform.position, transform.forward),
            };
            camera.cameraType = CameraMain.CameraType.Free;
        }

        public void Exit()
        {
            var session = _session;
            if (session == null)
            {
                return;
            }
            _session = null;

            var camera = session.camera;
            if (camera != null && camera.cameraType == CameraMain.CameraType.Free)
            {
                camera.transform.SetPositionAndRotation(session.savedPosition, session.savedRotation);
                camera.cameraType = CameraMain.CameraType.Target;
            }
        }

        public override void Update()
        {
            // カメラが消えたかゲームが種類を戻したなら、ゲームの操作に任せて戻さない
            if (_session != null && (_session.camera == null || _session.camera.cameraType != CameraMain.CameraType.Free))
            {
                _session = null;
            }

            if (config.GetKeyDown(KeyBindType.FreeCamera))
            {
                Toggle();
            }

            if (_session == null || windowManager.isTyping)
            {
                return;
            }

            var input = new FreeCameraInput
            {
                move = new Vector3(
                    KeyAxis(KeyCode.D, KeyCode.A),
                    KeyAxis(KeyCode.E, KeyCode.Q),
                    KeyAxis(KeyCode.W, KeyCode.S)),
                look = Input.GetMouseButton(1) && windowManager.isCameraDragFromOutside
                    ? new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"))
                    : Vector2.zero,
                wheel = windowManager.isMouseOverWindow ? 0f : Input.mouseScrollDelta.y,
                fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
            };

            var pose = FreeCameraMotion.Step(
                _session.pose, input, Time.unscaledDeltaTime, config.freeCameraMoveSpeed, config.freeCameraLookSpeed);
            _session.pose = pose;
            _session.camera.transform.SetPositionAndRotation(pose.position, Quaternion.Euler(pose.pitch, pose.yaw, 0f));
        }

        private static float KeyAxis(KeyCode positive, KeyCode negative)
        {
            return (Input.GetKey(positive) ? 1f : 0f) - (Input.GetKey(negative) ? 1f : 0f);
        }

        public override void OnPluginDisable()
        {
            Exit();
        }

        public override void OnChangedSceneLevel(Scene scene, LoadSceneMode sceneMode)
        {
            Exit();
        }
    }
}
