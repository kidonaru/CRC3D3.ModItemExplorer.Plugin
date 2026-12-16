using System;
using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>配置モデルの TransformGizmo をまとめて持つ。Update を毎フレーム呼ぶ</summary>
    public class ModelGizmoManager
    {
        private static ModelGizmoManager _instance;
        public static ModelGizmoManager instance
            => _instance ?? (_instance = new ModelGizmoManager());

        private readonly Dictionary<GameObject, TransformGizmo> _gizmos
            = new Dictionary<GameObject, TransformGizmo>();

        private GizmoTool _tool = GizmoTool.Move;
        private bool _useLocalSpace = true;
        private bool _visible;

        private bool _targetSelectedOnly;
        private GameObject _selectedTarget;

        private bool _isDrawHooked;

        private bool _drawFailed;

        private static bool isPluginEnabled
        {
            get
            {
                var plugin = ModItemExplorer.instance;
                return plugin != null && plugin.isEnable;
            }
        }

        public bool isDragging { get; private set; }
        private TransformGizmo _dragGizmo;

        public Action<GameObject> onGrabbed;

        public void AddGizmo(GameObject target)
        {
            if (target == null || _gizmos.ContainsKey(target))
            {
                return;
            }
            var gizmo = new TransformGizmo
            {
                target = target.transform,
                tool = GetAppliedTool(target),
                sizeScale = SelfModelPlacer.GizmoScale,
                useLocalSpace = _useLocalSpace,
            };
            _gizmos[target] = gizmo;
        }

        public void RemoveGizmo(GameObject target)
        {
            if (target == null)
            {
                return;
            }
            TransformGizmo gizmo;
            if (_gizmos.TryGetValue(target, out gizmo))
            {
                if (_dragGizmo == gizmo)
                {
                    EndDrag();
                }
                _gizmos.Remove(target);
            }
        }

        public void SetToolAndVisible(GizmoTool tool, bool visible)
        {
            _tool = tool;
            _visible = visible;
            ApplyTool();
        }

        /// <summary>
        /// ギズモを表示する対象を絞る。selectedOnly が false なら全モデルに表示する。
        /// selectedOnly かつ target が null のときはどのモデルにも表示しない
        /// </summary>
        public void SetVisibleTarget(bool selectedOnly, GameObject target)
        {
            _targetSelectedOnly = selectedOnly;
            _selectedTarget = target;
            ApplyTool();
        }

        private GizmoTool GetAppliedTool(GameObject target)
        {
            if (!_visible)
            {
                return GizmoTool.None;
            }
            if (_targetSelectedOnly && target != _selectedTarget)
            {
                return GizmoTool.None;
            }
            return _tool;
        }

        private void ApplyTool()
        {
            foreach (var pair in _gizmos)
            {
                pair.Value.tool = GetAppliedTool(pair.Key);
            }
        }

        public void SetUseLocalSpace(bool useLocalSpace)
        {
            _useLocalSpace = useLocalSpace;
            foreach (var gizmo in _gizmos.Values)
            {
                gizmo.useLocalSpace = useLocalSpace;
            }
        }

        private readonly List<GameObject> _removeBuffer = new List<GameObject>();

        public void Update()
        {
            UpdateStandaloneInput();

            // Unity の == は破棄済みの GameObject も null とみなす
            _removeBuffer.Clear();
            foreach (var pair in _gizmos)
            {
                if (pair.Key == null)
                {
                    _removeBuffer.Add(pair.Key);
                }
            }
            foreach (var key in _removeBuffer)
            {
                RemoveGizmo(key);
            }
        }

        private bool TryBeginDrag(Camera camera, Vector2 rtPoint)
        {
            if (isDragging || !isPluginEnabled || FreeCameraManager.instance.pickingDestination)
            {
                return false;
            }

            if (WindowManager.instance.isMouseOverWindow)
            {
                return false;
            }

            GameObject grabbed = null;
            foreach (var pair in _gizmos)
            {
                var gizmo = pair.Value;
                if (gizmo.tool == GizmoTool.None || pair.Key == null || !pair.Key.activeInHierarchy)
                {
                    continue;
                }
                if (gizmo.TryBeginDrag(camera, rtPoint))
                {
                    _dragGizmo = gizmo;
                    isDragging = true;
                    grabbed = pair.Key;
                    break;
                }
            }

            if (grabbed == null)
            {
                return false;
            }

            if (onGrabbed != null)
            {
                try
                {
                    onGrabbed(grabbed);
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                }
            }
            return true;
        }

        private void UpdateDrag(Vector2 rtPoint)
        {
            if (_dragGizmo == null)
            {
                return;
            }
            var target = _dragGizmo.target;
            var previous = target.position;
            _dragGizmo.UpdateDrag(rtPoint);
            if (_dragGizmo.tool == GizmoTool.Move)
                SpawnPoint.SnapMove(target, previous, isGizmoDrag: true);
        }

        private void EndDrag()
        {
            if (_dragGizmo != null)
            {
                _dragGizmo.EndDrag();
            }
            _dragGizmo = null;
            isDragging = false;
        }

        private void DrawAll(Camera camera)
        {
            if (!isPluginEnabled)
            {
                return;
            }

            foreach (var gizmo in _gizmos.Values)
            {
                if (gizmo.target != null && gizmo.target.gameObject.activeInHierarchy) gizmo.Draw(camera);
            }
        }

        private void UpdateStandaloneInput()
        {
            if (_gizmos.Count == 0)
            {
                DetachDrawHook();
                return;
            }
            AttachDrawHook();

            var camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            if (isDragging)
            {
                if (!Input.GetMouseButton(0))
                {
                    EndDrag();
                }
                else
                {
                    UpdateDrag((Vector2)Input.mousePosition);
                }
                return;
            }

            if (!Input.GetMouseButtonDown(0))
            {
                return;
            }

            TryBeginDrag(camera, (Vector2)Input.mousePosition);
        }

        private void AttachDrawHook()
        {
            if (_isDrawHooked)
            {
                return;
            }
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            _isDrawHooked = true;
        }

        private void DetachDrawHook()
        {
            if (!_isDrawHooked)
            {
                return;
            }
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            _isDrawHooked = false;
        }

        /// <summary>URP では Camera.OnPostRender が呼ばれないので、メインカメラの描画の終わりに描く</summary>
        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (_drawFailed || camera != Camera.main)
            {
                return;
            }

            try
            {
                DrawAll(camera);
            }
            catch (Exception e)
            {
                _drawFailed = true;
                MTEUtils.LogError("ギズモを描けなかったため、以後は描きません: {0}", e);
            }
        }
    }
}
