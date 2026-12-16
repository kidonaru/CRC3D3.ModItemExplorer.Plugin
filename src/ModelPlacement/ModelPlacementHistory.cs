using System;
using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class ModelPlacementHistory
    {
        private const float TransformEpsilon = 1e-4f;

        private const int UndoCapacity = 100;

        private readonly SelfModelPlacer _placer;

        public readonly ModelPlacementUndoStack undoStack = new ModelPlacementUndoStack(UndoCapacity);

        private bool _suppressed;

        private readonly Dictionary<StudioModelStatWrapper, ModelPlacementPresetItem> _baselines
            = new Dictionary<StudioModelStatWrapper, ModelPlacementPresetItem>();

        private bool _wasEditing;

        private readonly ReplacementTable<StudioModelStatWrapper> _replacements
            = new ReplacementTable<StudioModelStatWrapper>();

        public ModelPlacementHistory(SelfModelPlacer placer)
        {
            _placer = placer;
        }

        public void RunSuppressed(Action action)
        {
            var previous = _suppressed;
            _suppressed = true;
            try
            {
                action();
            }
            finally
            {
                _suppressed = previous;
            }
        }

        /// <summary>抑止中か破棄済みなら null</summary>
        public ModelPlacementPresetItem TryCaptureState(StudioModelStatWrapper model)
        {
            if (_suppressed)
            {
                return null;
            }

            return _placer.BuildPresetItem(model);
        }

        public void Undo()
        {
            var description = undoStack.Undo();
            if (description != null)
            {
                MTEUtils.Log("元に戻しました。{0}", description);
            }
        }

        public void Redo()
        {
            var description = undoStack.Redo();
            if (description != null)
            {
                MTEUtils.Log("やり直しました。{0}", description);
            }
        }

        public void Rebase(StudioModelStatWrapper model)
        {
            if (model == null)
            {
                return;
            }

            var state = _placer.BuildPresetItem(model);
            if (state == null)
            {
                _baselines.Remove(model);
                return;
            }

            _baselines[model] = state;
        }

        public void Forget(StudioModelStatWrapper model)
        {
            if (model != null)
            {
                _baselines.Remove(model);
            }
        }

        /// <summary>配置全体を入れ替えたあとに呼ぶ。それより前に積んだ生成と削除は戻せなくなる</summary>
        public void InvalidateAll()
        {
            undoStack.Clear();
            _baselines.Clear();
            _replacements.Clear();
        }

        /// <summary>毎フレーム呼ぶ。Transform の変更はマウスを離した時点で 1 件の履歴にまとめる</summary>
        public void UpdateTransformAggregation(
            List<StudioModelStatWrapper> models, bool isEditing)
        {
            if (!isEditing)
            {
                _wasEditing = false;
                return;
            }

            if (!_wasEditing)
            {
                _wasEditing = true;
                RebaseAll(models);
                return;
            }

            var settled = !Input.GetMouseButton(0) && !ModelGizmoManager.instance.isDragging;

            foreach (var model in models)
            {
                var current = _placer.BuildPresetItem(model);
                if (current == null)
                {
                    continue;
                }

                ModelPlacementPresetItem baseline;
                if (!_baselines.TryGetValue(model, out baseline))
                {
                    _baselines[model] = current;
                    continue;
                }

                string changeLabel;
                if (!TryBuildTransformChangeLabel(baseline, current, out changeLabel) || !settled)
                {
                    continue;
                }

                RegisterTransform(model, baseline, current, changeLabel);
                _baselines[model] = current;
            }

            RemoveStaleBaselines(models);
        }

        private void RebaseAll(List<StudioModelStatWrapper> models)
        {
            _baselines.Clear();
            foreach (var model in models)
            {
                Rebase(model);
            }
        }

        private void RemoveStaleBaselines(List<StudioModelStatWrapper> models)
        {
            List<StudioModelStatWrapper> stale = null;
            foreach (var model in _baselines.Keys)
            {
                if (!models.Contains(model))
                {
                    if (stale == null)
                    {
                        stale = new List<StudioModelStatWrapper>();
                    }
                    stale.Add(model);
                }
            }

            if (stale == null)
            {
                return;
            }

            foreach (var model in stale)
            {
                _baselines.Remove(model);
            }
        }

        internal void RegisterCreate(IReadOnlyList<StudioModelStatWrapper> models)
        {
            if (_suppressed) return;

            var states = new List<ModelPlacementPresetItem>(models.Count);
            foreach (var model in models)
            {
                var state = _placer.BuildPresetItem(model);
                _baselines[model] = state;
                states.Add(state);
            }

            undoStack.Register("モデル配置: " + ResolveDisplayName(states[0], models[0].displayName),
                () => RunSuppressed(() =>
                {
                    for (var i = models.Count - 1; i >= 0; i--)
                        _placer.DeleteModel(Resolve(models[i]));
                    ModItemManager.instance.UpdateModelItems();
                }),
                () => RunSuppressed(() =>
                {
                    for (var i = 0; i < models.Count; i++)
                    {
                        if (Restore(models[i], states[i])) continue;
                        for (var j = i - 1; j >= 0; j--) _placer.DeleteModel(Resolve(models[j]));
                        break;
                    }
                    ModItemManager.instance.UpdateModelItems();
                }));
        }

        internal void RegisterRename(StudioModelStatWrapper directory, string before, string after)
        {
            if (_suppressed) return;
            undoStack.Register("ディレクトリ名変更: " + after,
                () => Resolve(directory).displayName = before,
                () => Resolve(directory).displayName = after,
                () => IsAlive(directory));
        }

        internal void RegisterDelete(StudioModelStatWrapper model)
        {
            var state = TryCaptureState(model);
            if (state == null) return;

            var children = new Dictionary<StudioModelStatWrapper, ModelPlacementPresetItem>();
            foreach (var child in _placer.modelList)
            {
                if (_placer.GetAttachState(child)?.parentModelName == model.name && IsAlive(child))
                    children.Add(child, _placer.BuildPresetItem(child));
            }

            undoStack.Register("モデル削除: " + ResolveDisplayName(state, model.displayName),
                () => RunSuppressed(() =>
                {
                    if (!Restore(model, state)) return;
                    foreach (var child in children)
                    {
                        if (IsAlive(child.Key)) ApplyAttachState(child.Key, child.Value);
                    }
                    ModItemManager.instance.UpdateModelItems();
                }),
                () => RunSuppressed(() =>
                {
                    _placer.DeleteModel(Resolve(model));
                    ModItemManager.instance.UpdateModelItems();
                }));
        }

        private bool Restore(StudioModelStatWrapper model, ModelPlacementPresetItem state)
        {
            var restored = _placer.RestoreModel(state);
            if (restored == null) return false;
            _replacements.Replace(Resolve(model), restored);
            Rebase(restored);
            return true;
        }

        /// <summary>変化があったときだけ呼ぶ</summary>
        public void RegisterVisible(
            StudioModelStatWrapper model, ModelPlacementPresetItem state, bool visible)
        {
            if (state == null)
            {
                return;
            }

            _baselines[model] = state;

            var description = (visible ? "モデル表示: " : "モデル非表示: ")
                + ResolveDisplayName(state, model?.displayName);
            undoStack.Register(
                description,
                () => RunSuppressed(() => _placer.SetVisible(Resolve(model), !visible)),
                () => RunSuppressed(() => _placer.SetVisible(Resolve(model), visible)),
                () => IsAlive(model));
        }

        /// <summary>変化があったときだけ呼ぶ</summary>
        public void RegisterLayer(
            StudioModelStatWrapper model, ModelPlacementPresetItem state, ModelLayerType layerType)
        {
            if (state == null)
            {
                return;
            }

            var beforeLayer = state.layer;
            var afterLayer = SelfModelPlacer.ToLayer(layerType);

            _baselines[model] = state;

            var description = "モデルレイヤー変更: "
                + ResolveDisplayName(state, model?.displayName);
            undoStack.Register(
                description,
                () => RunSuppressed(() => _placer.SetLayer(Resolve(model), beforeLayer)),
                () => RunSuppressed(() => _placer.SetLayer(Resolve(model), afterLayer)),
                () => IsAlive(model));
        }

        public void RegisterAttach(StudioModelStatWrapper model, ModelPlacementPresetItem before)
        {
            if (before == null)
            {
                return;
            }

            var after = _placer.BuildPresetItem(model);
            if (after == null)
            {
                return;
            }

            _baselines[model] = after;

            var description = "モデルアタッチ: "
                + (ModItemManager.instance.GetModelDisplayName(model) ?? ResolveDisplayName(after, null))
                + " → " + GetAttachLabel(after);
            undoStack.Register(
                description,
                () => ApplyAttachState(model, before),
                () => ApplyAttachState(model, after),
                () => IsAlive(model));
        }

        private void ApplyAttachState(StudioModelStatWrapper model, ModelPlacementPresetItem state)
        {
            model = Resolve(model);
            RunSuppressed(() =>
            {
                if (!_placer.RestoreAttachState(model, state))
                {
                    MTEUtils.LogWarning("アタッチ先モデルが見つからないためワールド配置に戻します。{0}",
                        state.attachModelName);
                }
                _placer.ApplyTransform(model, state);
                Rebase(model);
            });
        }

        private void RegisterTransform(
            StudioModelStatWrapper model,
            ModelPlacementPresetItem before,
            ModelPlacementPresetItem after,
            string changeLabel)
        {
            var description = "モデル" + changeLabel + ": " + ResolveDisplayName(after, model?.displayName);
            undoStack.Register(
                description,
                () => ApplyTransformState(model, before),
                () => ApplyTransformState(model, after),
                () => IsAlive(model));
        }

        private void ApplyTransformState(StudioModelStatWrapper model, ModelPlacementPresetItem state)
        {
            model = Resolve(model);
            RunSuppressed(() =>
            {
                _placer.ApplyTransform(model, state);
                Rebase(model);
            });
        }

        private static bool TryBuildTransformChangeLabel(
            ModelPlacementPresetItem a, ModelPlacementPresetItem b, out string label)
        {
            var changes = new List<string>(3);
            if (!IsSame(a.posX, b.posX) || !IsSame(a.posY, b.posY) || !IsSame(a.posZ, b.posZ))
            {
                changes.Add("移動");
            }
            if (!IsSame(a.rotX, b.rotX) || !IsSame(a.rotY, b.rotY) || !IsSame(a.rotZ, b.rotZ))
            {
                changes.Add("回転");
            }
            if (!IsSame(a.sclX, b.sclX) || !IsSame(a.sclY, b.sclY) || !IsSame(a.sclZ, b.sclZ))
            {
                changes.Add("拡縮");
            }

            label = string.Join("・", changes.ToArray());
            return changes.Count > 0;
        }

        private static bool IsSame(float a, float b)
        {
            return Mathf.Abs(a - b) < TransformEpsilon;
        }

        private StudioModelStatWrapper Resolve(StudioModelStatWrapper model)
        {
            return _replacements.Resolve(model);
        }

        private bool IsAlive(StudioModelStatWrapper model)
        {
            return Resolve(model)?.obj as GameObject != null;
        }

        private static string ResolveDisplayName(ModelPlacementPresetItem state, string fallbackName)
        {
            var menu = ModItemManager.instance.GetMenu(state.fileName);
            if (menu != null && !string.IsNullOrEmpty(menu.name))
            {
                return menu.name;
            }
            return !string.IsNullOrEmpty(fallbackName) ? fallbackName : state.fileName;
        }

        private string GetAttachLabel(ModelPlacementPresetItem state)
        {
            if (!string.IsNullOrEmpty(state.attachModelName))
            {
                var parent = _placer.FindModelByName(state.attachModelName);
                var parentName = ModItemManager.instance.GetModelDisplayName(parent);
                return "モデル: " + (parentName ?? state.attachModelName);
            }
            var point = SelfModelPlacer.AttachPoints.Find(p => p.boneName == state.attachBoneName);
            if (point == null || point.boneName == null)
            {
                return "なし";
            }

            var maid = string.IsNullOrEmpty(state.attachMaidGuid)
                ? null : MTEUtils.GetMaidByGuid(state.attachMaidGuid);
            return maid != null ? MTEUtils.GetMaidName(maid) + " / " + point.displayName : point.displayName;
        }
    }
}
