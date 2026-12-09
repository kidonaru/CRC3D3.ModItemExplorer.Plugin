using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class HistoryTests
    {
        internal static PlacementState State(int id, string menu = "chair.menu", float x = 0f) => new PlacementState
        {
            Id = id,
            MenuPath = menu,
            DisplayName = "表示名" + id,
            Position = new Vector3(x, 1f, 2f),
        };

        private static PlacementState Moved(PlacementState s, float x)
        {
            var moved = s.Clone();
            moved.Position = new Vector3(x, moved.Position.y, moved.Position.z);
            return moved;
        }

        [Fact]
        public void Plan_CreatesMissing_DeletesExtra_UpdatesChanged_AndSkipsEqual()
        {
            var current = new[] { State(1), State(2), State(3) };
            var target = new[] { State(2), Moved(State(3), 5f), State(4) };

            var plan = HistoryReconciler.Plan(current, target);

            Assert.Equal(new[] { 1 }, plan.Deletes);
            Assert.Equal(new[] { 4 }, plan.Creates.Select(s => s.Id));
            Assert.Equal(new[] { 3 }, plan.Updates.Select(s => s.Id));
            Assert.Equal(5f, plan.Updates[0].Position.x);
        }

        [Fact]
        public void Plan_RecreatesWhenMenuChanges_ButNotForCaseOnly()
        {
            var current = new[] { State(1, "chair.menu"), State(2, "desk.menu") };
            var target = new[] { State(1, "table.menu"), State(2, "DESK.menu") };

            var plan = HistoryReconciler.Plan(current, target);

            Assert.Equal(new[] { 1 }, plan.Deletes);
            Assert.Equal(new[] { 1 }, plan.Creates.Select(s => s.Id));
            Assert.Empty(plan.Updates);
        }

        [Fact]
        public void Plan_IgnoresBonePose_ButNotAttachTarget()
        {
            var attached = State(1);
            attached.AttachCharacterGuid = "guid";
            attached.AttachBoneName = "Bip01 Head";
            var boneMoved = attached.Clone();
            boneMoved.BonePosition = new Vector3(9f, 9f, 9f);
            var detached = attached.Clone();
            detached.AttachCharacterGuid = null;
            detached.AttachBoneName = null;

            Assert.Empty(HistoryReconciler.Plan(new[] { attached }, new[] { boneMoved }).Updates);
            Assert.Single(HistoryReconciler.Plan(new[] { attached }, new[] { detached }).Updates);
        }

        [Fact]
        public void Plan_DetectsRotationScaleVisibilityAndNameChanges()
        {
            var baseState = State(1);
            var rotated = baseState.Clone();
            rotated.Rotation = new Quaternion(0f, 0.70710677f, 0f, 0.70710677f);
            var scaled = baseState.Clone();
            scaled.Scale = new Vector3(1f, 2f, 1f);
            var hidden = baseState.Clone();
            hidden.Visible = false;
            var renamed = baseState.Clone();
            renamed.DisplayName = "別名";

            foreach (var changed in new[] { rotated, scaled, hidden, renamed })
                Assert.Single(HistoryReconciler.Plan(new[] { baseState }, new[] { changed }).Updates);
        }

        [Fact]
        public void Diff_KeepsOnlyChangedPlacements_WithAddsAndDeletes()
        {
            var before = new[] { State(1), State(2), State(3) };
            var after = new[] { State(1), Moved(State(2), 7f), State(4) };

            var entry = HistoryReconciler.Diff("操作", before, after);

            Assert.Equal("操作", entry.Label);
            Assert.Equal(new[] { 2, 3 }, entry.Before.Select(s => s.Id).OrderBy(i => i));
            Assert.Equal(new[] { 2, 4 }, entry.After.Select(s => s.Id).OrderBy(i => i));
            Assert.Equal(new[] { 2, 3, 4 }, entry.Ids.OrderBy(i => i));
        }

        [Fact]
        public void Diff_ReturnsNull_WhenNothingChanged()
        {
            Assert.Null(HistoryReconciler.Diff("操作", new[] { State(1) }, new[] { State(1) }));
        }

        [Fact]
        public void Diff_CopiesStates_SoLaterEditsDoNotLeakIntoHistory()
        {
            var after = State(1);
            var entry = HistoryReconciler.Diff("追加", new PlacementState[0], new[] { after });

            after.Position = new Vector3(100f, 0f, 0f);

            Assert.Equal(0f, entry.After[0].Position.x);
        }

        [Fact]
        public void UndoThenRedo_ThroughPlan_ReachesEachSideExactly()
        {
            var before = new[] { State(1), State(2) };
            var after = new[] { Moved(State(1), 3f), State(5, "lamp.menu") };
            var entry = HistoryReconciler.Diff("操作", before, after);

            var undone = Apply(after, entry.Ids, entry.Before);
            var redone = Apply(undone, entry.Ids, entry.After);

            AssertSameStates(before, undone);
            AssertSameStates(after, redone);
        }

        /// <summary>PlacementManager と同じく、Ids の配置だけを Plan に渡して結果を組み立てる</summary>
        private static PlacementState[] Apply(PlacementState[] current, ISet<int> ids, IReadOnlyList<PlacementState> target)
        {
            var plan = HistoryReconciler.Plan(current.Where(s => ids.Contains(s.Id)), target);
            var result = current.Where(s => !plan.Deletes.Contains(s.Id)).ToDictionary(s => s.Id);
            foreach (var s in plan.Creates.Concat(plan.Updates))
                result[s.Id] = s.Clone();
            return result.Values.OrderBy(s => s.Id).ToArray();
        }

        private static void AssertSameStates(PlacementState[] expected, PlacementState[] actual)
        {
            Assert.Equal(expected.Length, actual.Length);
            foreach (var (e, a) in expected.OrderBy(s => s.Id).Zip(actual.OrderBy(s => s.Id)))
                Assert.True(e.SameAs(a), $"Id {e.Id} が一致しません");
        }

        [Fact]
        public void History_UndoRedoOrder_AndNewPushClearsRedo()
        {
            var history = new PlacementHistory();
            var a = HistoryReconciler.Diff("a", new PlacementState[0], new[] { State(1) });
            var b = HistoryReconciler.Diff("b", new PlacementState[0], new[] { State(2) });
            var c = HistoryReconciler.Diff("c", new PlacementState[0], new[] { State(3) });
            history.Push(a);
            history.Push(b);

            Assert.Same(b, history.TakeUndo());
            Assert.Same(a, history.TakeUndo());
            Assert.Null(history.TakeUndo());
            Assert.Same(a, history.TakeRedo());
            history.Push(c);

            Assert.Equal(0, history.RedoCount);
            Assert.Null(history.TakeRedo());
            Assert.Same(c, history.TakeUndo());
            Assert.Same(a, history.TakeUndo());
        }

        [Fact]
        public void History_DropsOldestBeyondCapacity()
        {
            var history = new PlacementHistory();
            for (var i = 1; i <= PlacementHistory.Capacity + 5; i++)
                history.Push(HistoryReconciler.Diff("op" + i, new PlacementState[0], new[] { State(i) }));

            Assert.Equal(PlacementHistory.Capacity, history.UndoCount);
            HistoryEntry last = null;
            while (history.UndoCount > 0)
                last = history.TakeUndo();
            Assert.Equal("op6", last.Label);
        }

        [Fact]
        public void History_Clear_ForgetsBothSides()
        {
            var history = new PlacementHistory();
            history.Push(HistoryReconciler.Diff("a", new PlacementState[0], new[] { State(1) }));
            history.Push(HistoryReconciler.Diff("b", new PlacementState[0], new[] { State(2) }));
            history.TakeUndo();

            history.Clear();

            Assert.Null(history.TakeUndo());
            Assert.Null(history.TakeRedo());
        }
    }
}
