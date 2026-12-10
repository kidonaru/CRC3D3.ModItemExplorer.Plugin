using UnityEngine;
using UnityEngine.SceneManagement;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// ウィンドウを表示していて設定がオンの間、ゲームのカメラを Free にして COM3D2 と同じ操作で動かす。
    /// 抜けるときは入る前の位置と向きへ戻して Target に戻す
    /// </summary>
    public class FreeCameraManager : ManagerBase
    {
        private sealed class Session
        {
            public CameraMain camera;
            public Vector3 savedPosition;
            public Quaternion savedRotation;
            public FreeCameraOrbit orbit;
        }

        private Session _session = null;

        public bool isActive => _session != null;

        /// <summary>フリーカメラが回っている注視点。フリーカメラでなければ null</summary>
        public Vector3? pivot => _session?.orbit.target;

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
                orbit = FreeCameraMotion.Enter(
                    transform.position, transform.forward, Vector3.Dot(camera.targetPosition - transform.position, transform.forward)),
            };
            camera.cameraType = CameraMain.CameraType.Free;
        }

        private void Exit()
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

            if (config.freeCameraEnabled && _session == null)
            {
                Enter();
            }
            else if (!config.freeCameraEnabled && _session != null)
            {
                Exit();
            }

            if (_session == null)
            {
                return;
            }

            var orbit = FreeCameraMotion.Step(_session.orbit, ReadInput());
            _session.orbit = orbit;
            _session.camera.transform.SetPositionAndRotation(
                FreeCameraMotion.Position(orbit), Quaternion.Euler(orbit.pitch, orbit.yaw, 0f));
        }

        private static FreeCameraInput ReadInput()
        {
            if (windowManager.isTyping)
            {
                return new FreeCameraInput();
            }

            var mouse = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            var isDragFromOutside = windowManager.isCameraDragFromOutside && !ModelGizmoManager.instance.isDragging;
            return new FreeCameraInput
            {
                rotate = isDragFromOutside && (Input.GetMouseButton(0) || Input.GetMouseButton(1)) ? mouse : Vector2.zero,
                pan = isDragFromOutside && Input.GetMouseButton(2) ? mouse : Vector2.zero,
                zoom = windowManager.isMouseOverWindow ? 0f : Input.GetAxis("Mouse ScrollWheel"),
                move = new Vector3(KeyAxis(KeyCode.D, KeyCode.A), KeyAxis(KeyCode.E, KeyCode.Q), KeyAxis(KeyCode.W, KeyCode.S)),
                fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
            };
        }

        /// <summary>フリーカメラの移動に使うキー。フリーカメラの間はゲームに届かせない</summary>
        public static bool IsMoveKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.W:
                case KeyCode.A:
                case KeyCode.S:
                case KeyCode.D:
                case KeyCode.Q:
                case KeyCode.E:
                    return true;
                default:
                    return false;
            }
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
