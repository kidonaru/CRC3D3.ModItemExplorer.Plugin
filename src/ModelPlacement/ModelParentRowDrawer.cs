using System.Collections.Generic;
using System.Linq;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>コンボボックスの開閉状態を持つため、描く場所ごとにインスタンスを分ける</summary>
    public class ModelParentRowDrawer
    {
        private static SelfModelPlacer placer => SelfModelPlacer.instance;
        private static ModItemManager modItemManager => ModItemManager.instance;

        private readonly List<StudioModelStatWrapper> _candidates = new List<StudioModelStatWrapper>();

        private readonly GUIComboBox<StudioModelStatWrapper> _comboBox;

        private const float MinButtonWidth = 60f;

        public ModelParentRowDrawer()
        {
            _comboBox = new GUIComboBox<StudioModelStatWrapper>
            {
                items = _candidates,
                getName = (model, _) => model == null ? "なし" :
                    (model.isDirectory ? "[ディレクトリ] " : "") + modItemManager.GetModelDisplayName(model),
            };
        }

        public void Draw(GUIView view, StudioModelStatWrapper model, string label, float labelWidth, float rowHeight,
            GUIStyle labelStyle = null)
        {
            _candidates.Clear();
            _candidates.Add(null);
            foreach (var candidate in placer.modelList.OrderByDescending(m => m.isDirectory))
            {
                if (placer.CanAttachToModel(model, candidate)) _candidates.Add(candidate);
            }

            var parent = placer.GetParentModel(model);

            view.BeginHorizontal();
            {
                view.DrawLabel(label, labelWidth, rowHeight, style: labelStyle);

                var remainingWidth = view.viewRect.width - view.padding.x * 2 - view.currentPos.x;
                var buttonWidth = remainingWidth - GUIComboBoxBase.ARROW_SIZE * 2;
                _comboBox.buttonSize = new Vector2(Mathf.Max(MinButtonWidth, buttonWidth), 20);
                _comboBox.contentSize.x = _comboBox.buttonSize.x;

                _comboBox.currentIndex = Mathf.Max(0, _candidates.IndexOf(parent));
                _comboBox.onSelected = (selected, _) =>
                {
                    if (selected != null)
                    {
                        placer.AttachToModelFromUI(model, selected);
                    }
                    else if (placer.GetParentModel(model) != null)
                    {
                        placer.AttachFromUI(model, null, SelfModelPlacer.AttachPoints[0]);
                    }
                };
                _comboBox.DrawButton(view);
            }
            view.EndLayout();
        }
    }
}
