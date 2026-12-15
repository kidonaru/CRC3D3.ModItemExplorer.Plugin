using CrcMove.Controller;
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
            public FreeCameraOrbit? previousOrbit;
            public Vector3? dragAnchor;
            public bool pickingDestination;
            public bool canMoveHere;
        }

        private Session _session = null;

        public bool isActive => _session != null;
        public bool pickingDestination => _session?.pickingDestination == true;

        public bool canMoveHere => _session?.canMoveHere == true;

        public void ToggleDestination()
        {
            if (_session == null) return;
            _session.pickingDestination = !_session.pickingDestination;
            _session.canMoveHere = false;
            _session.dragAnchor = null;
        }

        public bool isOverhead => _session?.previousOrbit != null;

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
            DestinationGround.Clear();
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

        public void Focus(Bounds bounds)
        {
            if (_session == null)
            {
                return;
            }
            var camera = _session.camera.camera;
            _session.dragAnchor = null;
            _session.orbit = FreeCameraMotion.Focus(_session.orbit, bounds, camera.fieldOfView, camera.aspect,
                camera.farClipPlane, isOverhead);
        }

        public void ToggleOverhead()
        {
            if (_session == null)
            {
                return;
            }

            var orbit = _session.orbit;
            _session.dragAnchor = null;
            if (_session.previousOrbit.HasValue)
            {
                _session.orbit = _session.previousOrbit.Value;
                _session.previousOrbit = null;
                return;
            }

            _session.previousOrbit = new FreeCameraOrbit(orbit.target, orbit.distance, orbit.yaw, orbit.pitch);
            var player = PlayerMoveController.Instance;
            _session.orbit = FreeCameraMotion.EnterOverhead(orbit, player != null ? player.transform.position.y : orbit.target.y);
        }

        public override void Update()
        {
            // カメラが消えたかゲームが種類を戻したなら、ゲームの操作に任せて戻さない
            if (_session != null && (_session.camera == null || _session.camera.cameraType != CameraMain.CameraType.Free))
            {
                Exit();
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

            if (pickingDestination)
            {
                if (Input.GetMouseButtonDown(1) || !PlayerEscape.CanEscape)
                    _session.pickingDestination = false;
                else if (!windowManager.isMouseOverWindow)
                {
                    var camera = _session.camera.camera;
                    var clicked = Input.GetMouseButtonDown(0);
                    _session.canMoveHere = PlayerEscape.TryMoveTo(camera.ScreenPointToRay(Input.mousePosition),
                        camera.farClipPlane, previewOnly: !clicked);
                    if (clicked && _session.canMoveHere)
                        _session.pickingDestination = false;
                }
                return;
            }

            if (!windowManager.isTyping && !ModelGizmoManager.instance.isDragging && Input.GetKeyDown(KeyCode.F))
            {
                ToggleOverhead();
            }

            var input = ReadInput();
            var orbit = FreeCameraMotion.Step(_session.orbit, input, _session.camera.camera.farClipPlane, isOverhead);
            _session.orbit = orbit;
            _session.camera.transform.SetPositionAndRotation(
                FreeCameraMotion.Position(orbit), Quaternion.Euler(orbit.pitch, orbit.yaw, 0f));
        }

        private FreeCameraInput ReadInput()
        {
            if (windowManager.isTyping)
            {
                _session.dragAnchor = null;
                return new FreeCameraInput();
            }

            var isDragFromOutside = windowManager.isCameraDragFromOutside && !ModelGizmoManager.instance.isDragging;
            var pan = isDragFromOutside && Input.GetMouseButton(2);
            if (isOverhead && pan)
            {
                DragGround(_session);
            }
            else
            {
                _session.dragAnchor = null;
            }

            var rotate = Input.GetMouseButton(1) || (!isOverhead && Input.GetMouseButton(0));
            var mouse = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            return new FreeCameraInput
            {
                rotate = isDragFromOutside && rotate ? mouse : Vector2.zero,
                pan = pan && !isOverhead ? mouse : Vector2.zero,
                zoom = windowManager.isMouseOverWindow ? 0f : Input.GetAxis("Mouse ScrollWheel"),
                move = new Vector3(KeyAxis(KeyCode.D, KeyCode.A), KeyAxis(KeyCode.E, KeyCode.Q), KeyAxis(KeyCode.W, KeyCode.S)),
                fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
            };
        }

        private static void DragGround(Session session)
        {
            var ray = session.camera.camera.ScreenPointToRay(Input.mousePosition);
            var ground = new Plane(Vector3.up, session.orbit.target);
            if (!ground.Raycast(ray, out var distance))
            {
                session.dragAnchor = null;
                return;
            }
            var point = ray.GetPoint(distance);
            session.dragAnchor ??= point;
            var delta = session.dragAnchor.Value - point;
            delta.y = 0f;
            session.orbit.target += delta;
            session.orbit.targetGoal = session.orbit.target;
        }

        /// <summary>フリーカメラの操作中はゲームに届かせない</summary>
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
                case KeyCode.F:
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
