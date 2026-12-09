using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// 配置の一覧を持つ唯一の場所。UI・ギズモ・履歴はここを通してだけ配置を変える。
    /// 正は各配置の PlacementState で、GameObject の Transform はそこから毎回作る。メインスレッドだけで使う
    /// </summary>
    public sealed class PlacementManager : IDisposable
    {
        private const string RootName = "CRC3D3.ModItemExplorer.Plugin";
        private const float BoneRetrySeconds = 1f;

        private readonly ModLibrary _library;
        private readonly List<PlacedModel> _placements = new List<PlacedModel>();
        private readonly PlacementHistory _history = new PlacementHistory();
        private GameObject _root;
        private int _nextId = 1;
        private int _changeDepth;
        private string _changeLabel;
        private PlacementState[] _changeBefore;

        /// <summary>Id の順</summary>
        public IReadOnlyList<PlacedModel> Placements => _placements;
        /// <summary>選んでいなければ 0</summary>
        public int SelectedId { get; private set; }
        public bool CanUndo => _changeDepth == 0 && _history.UndoCount > 0;
        public bool CanRedo => _changeDepth == 0 && _history.RedoCount > 0;
        /// <summary>配置の増減、値、読み込みの結果、アタッチ先なしの状態、履歴のどれかが変わった。ボーンへの追従だけでは呼ばない</summary>
        public event Action Changed;
        public event Action SelectionChanged;

        public PlacementManager(ModLibrary library)
        {
            _library = library;
            _library.CatalogChanged += RetryFailedLoads;
        }

        public PlacedModel Find(int id) => _placements.Find(p => p.Id == id);

        public PlacementState[] CaptureStates() => _placements.Select(p => p.CaptureState()).ToArray();

        /// <summary>
        /// menuPath の .menu を読み込み、見た目 (レンダラーの bounds) の底面の中心が point に来るようにワールドに置く。
        /// 読み込めなければ何も足さずに null を返す
        /// </summary>
        public PlacedModel Add(string menuPath, string displayName, Vector3 point, Quaternion rotation, out string error)
        {
            var content = LoadContent(menuPath, out error);
            if (content == null)
                return null;
            var bounds = content.Renderer.bounds;
            var bottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) - content.Root.transform.position;
            PlacedModel placed = null;
            var state = new PlacementState
            {
                Id = _nextId,
                MenuPath = menuPath,
                DisplayName = displayName,
                Position = point - rotation * bottom,
                Rotation = rotation,
            };
            Change("追加", () => placed = Create(state, content, null));
            return placed;
        }

        public bool Delete(int id) => Change(id, "削除", Remove);

        public void DeleteAll()
        {
            if (_placements.Count > 0)
                Change("すべて削除", () => _placements.ToList().ForEach(Remove));
        }

        /// <summary>0 で選択を外す。無い Id は無視する</summary>
        public void Select(int id)
        {
            if (id == SelectedId || (id != 0 && Find(id) == null))
                return;
            SelectedId = id;
            SelectionChanged?.Invoke();
        }

        /// <summary>アタッチ中はボーン基準、それ以外はワールドの値で置く</summary>
        public bool SetPose(int id, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            return Change(id, "移動", placed => SetPoseCore(placed, position, rotation, scale));
        }

        /// <summary>ギズモ用。ワールドの姿勢を受け取り、アタッチ中ならボーンの最後の姿勢を基準にしたオフセットに直す</summary>
        public bool SetWorldPose(int id, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            return Change(id, "移動", placed =>
            {
                var state = placed.state;
                if (state.IsAttached)
                {
                    var inverse = Quaternion.Inverse(state.BoneRotation);
                    position = inverse * (position - state.BonePosition);
                    rotation = inverse * rotation;
                }
                SetPoseCore(placed, position, rotation, scale);
            });
        }

        public bool SetVisible(int id, bool visible)
        {
            return Change(id, visible ? "表示" : "非表示", placed =>
            {
                placed.state.Visible = visible;
                placed.Wrapper.SetActive(visible);
            });
        }

        /// <summary>target が null ならワールドへ戻す。どちらも今のワールドの姿勢を保つ</summary>
        public bool Attach(int id, AttachTarget target, out string error)
        {
            error = null;
            var placed = Find(id);
            if (placed == null)
            {
                error = $"配置 {id} がありません";
                return false;
            }
            var next = placed.CaptureState();
            var wrapper = placed.Wrapper.transform;
            if (target == null)
            {
                next.AttachCharacterGuid = null;
                next.AttachBoneName = null;
                next.Position = wrapper.localPosition;
                next.Rotation = wrapper.localRotation;
            }
            else
            {
                var bone = FindBone(target.CharacterGuid, target.BoneName, out _);
                if (bone == null)
                {
                    error = $"アタッチ先のボーンが見つかりません: {target.BoneName}";
                    return false;
                }
                var inverse = Quaternion.Inverse(bone.rotation);
                next.Position = inverse * (wrapper.position - bone.position);
                next.Rotation = inverse * wrapper.rotation;
                next.AttachCharacterGuid = target.CharacterGuid;
                next.AttachBoneName = target.BoneName;
                next.BonePosition = bone.position;
                next.BoneRotation = bone.rotation;
            }
            Change(target == null ? "アタッチを外す" : "アタッチ", () => Apply(placed, next));
            return true;
        }

        /// <summary>
        /// .menu から読み直す。先に今の中身を片付けるので、ほかの配置と共有していないテクスチャはファイルから読み直す。
        /// 読み込めなければ中身を空にして理由を返す。状態と履歴は変えない
        /// </summary>
        public bool Reload(int id, out string error)
        {
            var placed = Find(id);
            if (placed == null)
            {
                error = $"配置 {id} がありません";
                return false;
            }
            placed.Content?.Dispose();
            SetContent(placed, LoadContent(placed.MenuPath, out error), error);
            Changed?.Invoke();
            return placed.Content != null;
        }

        /// <summary>今の配置をすべて states に置き換える (プリセットの読込)。履歴 1 件になる</summary>
        public void ReplaceAll(IEnumerable<PlacementState> states, string label)
        {
            Change(label, () => Execute(HistoryReconciler.Plan(_placements.Select(p => p.state), states)));
        }

        /// <summary>
        /// 対の CommitChange までの操作を履歴 1 件にまとめる。ギズモのドラッグや数値入力の確定までを囲む。
        /// 入れ子にしてよく、外側の CommitChange で 1 件になる。開いている間は Undo と Redo をしない
        /// </summary>
        public void BeginChange(string label)
        {
            if (_changeDepth++ > 0)
                return;
            _changeLabel = label;
            _changeBefore = CaptureStates();
        }

        public void CommitChange()
        {
            if (_changeDepth == 0)
                return;
            if (--_changeDepth == 0)
            {
                var entry = HistoryReconciler.Diff(_changeLabel, _changeBefore, _placements.Select(p => p.state));
                _changeBefore = null;
                if (entry != null)
                    _history.Push(entry);
            }
            Changed?.Invoke();
        }

        public bool Undo()
        {
            if (!CanUndo)
                return false;
            var entry = _history.TakeUndo();
            Reconcile(entry.Ids, entry.Before);
            return true;
        }

        public bool Redo()
        {
            if (!CanRedo)
                return false;
            var entry = _history.TakeRedo();
            Reconcile(entry.Ids, entry.After);
            return true;
        }

        /// <summary>配置をすべて消し、履歴も忘れる。シーンが切り替わったときに呼ぶ</summary>
        public void Clear()
        {
            foreach (var placed in _placements)
                Destroy(placed);
            _placements.Clear();
            _history.Clear();
            _changeDepth = 0;
            _changeBefore = null;
            Select(0);
            Changed?.Invoke();
        }

        /// <summary>アタッチしたものをボーンに追従させ、外から破棄されたものを片付ける。毎フレーム呼ぶ</summary>
        public void LateUpdate()
        {
            var changed = false;
            for (var i = _placements.Count - 1; i >= 0; i--)
            {
                var placed = _placements[i];
                if (placed.Wrapper == null || (placed.Content != null && placed.Content.Root == null))
                {
                    MTEUtils.LogWarning("{0}", $"配置 {placed.Id} の GameObject が外から破棄されたので片付けました");
                    Remove(placed);
                    changed = true;
                }
                else if (placed.state.IsAttached)
                {
                    changed |= Follow(placed);
                }
            }
            if (changed)
                Changed?.Invoke();
        }

        public void Dispose()
        {
            _library.CatalogChanged -= RetryFailedLoads;
            Clear();
            if (_root != null)
                Object.Destroy(_root);
        }

        private Transform Root
        {
            get
            {
                if (_root == null)
                {
                    _root = new GameObject(RootName);
                    Object.DontDestroyOnLoad(_root);
                }
                return _root.transform;
            }
        }

        private bool Change(int id, string label, Action<PlacedModel> change)
        {
            var placed = Find(id);
            if (placed == null)
                return false;
            Change(label, () => change(placed));
            return true;
        }

        private void Change(string label, Action change)
        {
            BeginChange(label);
            try
            {
                change();
            }
            finally
            {
                CommitChange();
            }
        }

        private void Reconcile(ISet<int> ids, IEnumerable<PlacementState> target)
        {
            Execute(HistoryReconciler.Plan(_placements.Where(p => ids.Contains(p.Id)).Select(p => p.state), target));
            Changed?.Invoke();
        }

        private void Execute(ReconcilePlan plan)
        {
            foreach (var id in plan.Deletes)
                Remove(Find(id));
            foreach (var state in plan.Creates)
            {
                var content = LoadContent(state.MenuPath, out var error);
                if (content == null)
                    MTEUtils.LogWarning("{0}", error);
                Create(state, content, error);
            }
            foreach (var state in plan.Updates)
                Apply(Find(state.Id), state);
        }

        private PlacedModel Create(PlacementState state, ModelInstance content, string loadError)
        {
            var wrapper = new GameObject($"{TextureStore.NamePrefix}Placement#{state.Id}");
            wrapper.transform.SetParent(Root, false);
            var placed = new PlacedModel(wrapper, state.Clone());
            SetContent(placed, content, loadError);
            var index = _placements.FindIndex(p => p.Id > state.Id);
            _placements.Insert(index < 0 ? _placements.Count : index, placed);
            _nextId = Math.Max(_nextId, state.Id + 1);
            Apply(placed, state);
            return placed;
        }

        private void Remove(PlacedModel placed)
        {
            _placements.Remove(placed);
            Destroy(placed);
            if (SelectedId == placed.Id)
                Select(0);
        }

        private static void Destroy(PlacedModel placed)
        {
            placed.Content?.Dispose();
            if (placed.Wrapper != null)
                Object.Destroy(placed.Wrapper);
        }

        private ModelInstance LoadContent(string menuPath, out string error)
        {
            var index = _library.Index;
            var path = index.Resolve(Path.GetFileName(menuPath), Path.GetDirectoryName(menuPath));
            if (path == null)
            {
                error = _library.State == LibraryState.Ready
                    ? $".menu が Mod フォルダーにありません: {menuPath}"
                    : $"Mod の一覧を読み込み中です: {menuPath}";
                return null;
            }
            var result = ModelLoader.LoadFromMenu(path, index, _library.Textures);
            error = result.Error;
            return result.Instance;
        }

        private static void SetContent(PlacedModel placed, ModelInstance content, string error)
        {
            placed.Content = content;
            placed.LoadError = error;
            if (content != null)
                content.Root.transform.SetParent(placed.Wrapper.transform, false);
        }

        private void RetryFailedLoads()
        {
            var failed = _placements.Where(p => p.Content == null).ToList();
            foreach (var placed in failed)
                SetContent(placed, LoadContent(placed.MenuPath, out var error), error);
            if (failed.Count > 0)
                Changed?.Invoke();
        }

        /// <summary>状態をまるごと差し替える。アタッチ先は探し直す</summary>
        private static void Apply(PlacedModel placed, PlacementState state)
        {
            placed.state = state.Clone();
            placed.character = null;
            placed.bone = null;
            placed.nextBoneLookup = 0f;
            placed.Wrapper.SetActive(state.Visible);
            Follow(placed);
        }

        private static void SetPoseCore(PlacedModel placed, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var state = placed.state;
            state.Position = position;
            state.Rotation = rotation;
            state.Scale = scale;
            UpdateTransform(placed);
        }

        /// <returns>アタッチ先なしの状態が変わったら true</returns>
        private static bool Follow(PlacedModel placed)
        {
            var state = placed.state;
            var missing = false;
            if (state.IsAttached)
            {
                var bone = FindBone(placed);
                if (bone != null)
                {
                    state.BonePosition = bone.position;
                    state.BoneRotation = bone.rotation;
                }
                missing = bone == null;
            }
            var flipped = missing != placed.AttachTargetMissing;
            placed.AttachTargetMissing = missing;
            UpdateTransform(placed);
            return flipped;
        }

        /// <summary>アタッチ中はボーンの位置と回転だけを受け継ぎ、拡縮は受け継がない</summary>
        private static void UpdateTransform(PlacedModel placed)
        {
            var state = placed.state;
            var transform = placed.Wrapper.transform;
            if (state.IsAttached)
                transform.SetPositionAndRotation(state.BonePosition + state.BoneRotation * state.Position, state.BoneRotation * state.Rotation);
            else
                transform.SetLocalPositionAndRotation(state.Position, state.Rotation);
            transform.localScale = state.Scale;
        }

        private static Transform FindBone(PlacedModel placed)
        {
            var state = placed.state;
            if (placed.bone != null && placed.character != null && placed.character.status?.guid == state.AttachCharacterGuid)
                return placed.bone;
            if (Time.unscaledTime < placed.nextBoneLookup)
                return null;
            placed.nextBoneLookup = Time.unscaledTime + BoneRetrySeconds;
            placed.bone = FindBone(state.AttachCharacterGuid, state.AttachBoneName, out placed.character);
            return placed.bone;
        }

        /// <summary>GameMain.CharacterManager.allCharaList から status.guid でキャラを探し、body0.m_trBones の子孫から名前でボーンを探す</summary>
        private static Transform FindBone(string characterGuid, string boneName, out Maid character)
        {
            character = null;
            var manager = GameMain.CharacterManager;
            if (manager == null || manager.allCharaList == null)
                return null;
            foreach (var chara in manager.allCharaList)
            {
                if (chara == null || chara.status == null || chara.status.guid != characterGuid)
                    continue;
                var bones = chara.body0 != null ? chara.body0.m_trBones : null;
                if (bones == null)
                    return null;
                character = chara;
                return FindDescendant(bones, boneName);
            }
            return null;
        }

        private static Transform FindDescendant(Transform parent, string name)
        {
            for (var i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child.name == name)
                    return child;
                var found = FindDescendant(child, name);
                if (found != null)
                    return found;
            }
            return null;
        }
    }
}
