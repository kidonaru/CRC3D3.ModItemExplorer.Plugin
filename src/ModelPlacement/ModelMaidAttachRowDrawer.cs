using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>コンボボックスの開閉状態を持つため、描く場所ごとにインスタンスを分ける</summary>
    public class ModelMaidAttachRowDrawer
    {
        private static SelfModelPlacer placer => SelfModelPlacer.instance;

        private const float PointButtonWidth = 60f;

        private const float MinMaidButtonWidth = 40f;

        private readonly GUIComboBox<Maid> _maidComboBox = new GUIComboBox<Maid>
        {
            getName = (maid, _) => maid == null ? "なし" : MTEUtils.GetMaidName(maid),
            contentSize = new Vector2(150, 300),
        };

        private readonly GUIComboBox<SelfModelPlacer.AttachPoint> _pointComboBox
            = new GUIComboBox<SelfModelPlacer.AttachPoint>
        {
            items = SelfModelPlacer.AttachPoints,
            getName = (point, _) => point.displayName,
            buttonSize = new Vector2(PointButtonWidth, 20),
        };

        /// <summary>部位が「なし」の間に選んだメイド。部位を選ぶとこのメイドに付ける</summary>
        private Maid _pendingMaid;

        public void Draw(GUIView view, StudioModelStatWrapper model, string label, float labelWidth, float rowHeight,
            GUIStyle labelStyle = null)
        {
            var maids = MTEUtils.GetReadyMaidList();
            var attachedMaid = placer.GetAttachedMaid(model);

            if (attachedMaid != null && !maids.Contains(attachedMaid))
            {
                maids.Add(attachedMaid);
            }
            _maidComboBox.items = maids.Count > 0 ? maids : new List<Maid> { null };

            var maid = attachedMaid;
            if (maid == null)
            {
                maid = maids.Contains(_pendingMaid) ? _pendingMaid : null;
            }

            view.BeginHorizontal();
            {
                view.DrawLabel(label, labelWidth, rowHeight, style: labelStyle);

                var remainingWidth = view.viewRect.width - view.padding.x * 2 - view.currentPos.x;
                var maidWidth = remainingWidth - PointButtonWidth - GUIComboBoxBase.ARROW_SIZE * 4 - view.margin;
                _maidComboBox.buttonSize = new Vector2(Mathf.Max(MinMaidButtonWidth, maidWidth), 20);

                _maidComboBox.currentIndex = Mathf.Max(0, _maidComboBox.items.IndexOf(maid));
                _maidComboBox.onSelected = (selected, _) =>
                {
                    _pendingMaid = selected;

                    var current = placer.GetAttachedMaid(model);
                    if (current == null || current == selected)
                    {
                        return;
                    }

                    var pointIndex = placer.GetAttachPointIndex(model);
                    placer.AttachFromUI(model, selected, SelfModelPlacer.AttachPoints[pointIndex]);
                };
                _maidComboBox.DrawButton(view);

                _pointComboBox.currentIndex = placer.GetAttachPointIndex(model);
                _pointComboBox.onSelected = (point, _) =>
                {
                    if (point.boneName == null && placer.GetParentModel(model) != null)
                    {
                        return;
                    }
                    placer.AttachFromUI(model, _maidComboBox.currentItem, point);
                };
                _pointComboBox.DrawButton(view);
            }
            view.EndLayout();
        }
    }
}
