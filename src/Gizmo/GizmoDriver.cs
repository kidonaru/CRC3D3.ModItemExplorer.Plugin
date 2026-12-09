using System;
using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// 配置のギズモを描き、掴んで動かす。ウィンドウを開いている間だけ働く。
    /// 動かした結果は Wrapper から読んで PlacementManager.SetWorldPose へ渡し、1 回のドラッグを履歴 1 件にする
    /// </summary>
    internal sealed class GizmoDriver : IDisposable
    {
        private const float SizeScale = 0.5f;

        private readonly PlacementManager _placements;
        private readonly Dictionary<int, TransformGizmo> _gizmos = new Dictionary<int, TransformGizmo>();
        private readonly List<PlacedModel> _candidates = new List<PlacedModel>();
        private readonly List<int> _stale = new List<int>();
        private TransformGizmo _drag;
        private bool _enabled;

        public GizmoTool Tool { get; set; } = GizmoTool.Move;
        public GizmoSpace Space { get; set; } = GizmoSpace.Local;
        public GizmoVisibility Visibility { get; set; } = GizmoVisibility.All;
        public bool IsDragging => _drag != null;
        public int DraggingId { get; private set; }

        /// <summary>false にするとドラッグを確定して、描画と入力を止める</summary>
        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (!value)
                    EndDrag();
                _enabled = value;
            }
        }

        public GizmoDriver(PlacementManager placements)
        {
            _placements = placements;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        }

        /// <summary>毎フレーム呼ぶ。mouseOverWindow の間は掴まない</summary>
        public void Update(bool mouseOverWindow)
        {
            if (!_enabled)
                return;
            if (_drag != null)
            {
                if (Input.GetMouseButton(0) && _placements.Find(DraggingId) != null)
                    DragTo(Input.mousePosition);
                else
                    EndDrag();
                return;
            }
            if (Input.GetMouseButtonDown(0) && !mouseOverWindow)
                TryGrab(Input.mousePosition);
        }

        /// <summary>screenPoint (左下が原点のピクセル) がギズモの上なら掴み、その配置を選ぶ</summary>
        internal bool TryGrab(Vector2 screenPoint)
        {
            var camera = Camera.main;
            if (!_enabled || _drag != null || camera == null)
                return false;
            foreach (var placed in Candidates())
            {
                var gizmo = GizmoOf(placed);
                if (!gizmo.TryBeginDrag(camera, screenPoint))
                    continue;
                _drag = gizmo;
                DraggingId = placed.Id;
                _placements.Select(placed.Id);
                _placements.BeginChange("ギズモ");
                return true;
            }
            return false;
        }

        internal void DragTo(Vector2 screenPoint) => _drag?.UpdateDrag(screenPoint);

        internal void EndDrag()
        {
            if (_drag == null)
                return;
            _drag.EndDrag();
            _drag = null;
            DraggingId = 0;
            _placements.CommitChange();
        }

        /// <summary>今ギズモを出している配置。選択中のものが先</summary>
        internal List<PlacedModel> Candidates()
        {
            _candidates.Clear();
            if (Visibility == GizmoVisibility.Hidden)
                return _candidates;
            var selected = _placements.Find(_placements.SelectedId);
            if (IsShown(selected))
                _candidates.Add(selected);
            if (Visibility == GizmoVisibility.All)
            {
                foreach (var placed in _placements.Placements)
                {
                    if (placed != selected && IsShown(placed))
                        _candidates.Add(placed);
                }
            }
            return _candidates;
        }

        internal TransformGizmo GizmoOf(PlacedModel placed)
        {
            if (!_gizmos.TryGetValue(placed.Id, out var gizmo) || gizmo.target != placed.Wrapper.transform)
            {
                if (gizmo != null && gizmo == _drag)
                    EndDrag();
                var id = placed.Id;
                gizmo = new TransformGizmo { target = placed.Wrapper.transform, sizeScale = SizeScale };
                gizmo.onTransformChanged = () => OnDragged(id);
                _gizmos[id] = gizmo;
            }
            if (gizmo != _drag)
            {
                gizmo.tool = Tool;
                gizmo.space = Space;
            }
            return gizmo;
        }

        public void Dispose()
        {
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            Enabled = false;
        }

        private void OnDragged(int id)
        {
            var wrapper = _placements.Find(id)?.Wrapper.transform;
            if (wrapper != null)
                _placements.SetWorldPose(id, wrapper.position, wrapper.rotation, wrapper.localScale);
        }

        private static bool IsShown(PlacedModel placed) => placed != null && placed.Wrapper != null && placed.Wrapper.activeInHierarchy;

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (!_enabled || camera != Camera.main)
                return;
            try
            {
                foreach (var placed in Candidates())
                    GizmoOf(placed).Draw(camera);
                ForgetRemoved();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"ギズモを描けなかったため、ギズモを止めます: {e}");
                Enabled = false;
            }
        }

        private void ForgetRemoved()
        {
            _stale.Clear();
            foreach (var id in _gizmos.Keys)
            {
                if (_placements.Find(id) == null)
                    _stale.Add(id);
            }
            foreach (var id in _stale)
                _gizmos.Remove(id);
        }
    }
}
