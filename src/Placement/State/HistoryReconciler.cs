using System;
using System.Collections.Generic;
using System.Linq;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>1 回の操作で変わった配置の前後の状態</summary>
    public sealed class HistoryEntry
    {
        public string Label { get; }
        /// <summary>操作前の状態。この操作で足した配置は含まない</summary>
        public IReadOnlyList<PlacementState> Before { get; }
        /// <summary>操作後の状態。この操作で消した配置は含まない</summary>
        public IReadOnlyList<PlacementState> After { get; }

        internal HistoryEntry(string label, IReadOnlyList<PlacementState> before, IReadOnlyList<PlacementState> after)
        {
            Label = label;
            Before = before;
            After = after;
        }

        public ISet<int> Ids => new HashSet<int>(Before.Select(s => s.Id).Concat(After.Select(s => s.Id)));
    }

    /// <summary>current から target へ移す手順。PlacementManager は Deletes、Creates、Updates の順に行う</summary>
    public sealed class ReconcilePlan
    {
        public List<int> Deletes { get; } = new List<int>();
        public List<PlacementState> Creates { get; } = new List<PlacementState>();
        public List<PlacementState> Updates { get; } = new List<PlacementState>();
    }

    public static class HistoryReconciler
    {
        /// <summary>current のうち entry で変わった配置だけを、操作前 (Before) へ戻す手順</summary>
        public static ReconcilePlan PlanUndo(HistoryEntry entry, IEnumerable<PlacementState> current) => PlanFor(entry, current, entry.Before);

        /// <summary>current のうち entry で変わった配置だけを、操作後 (After) へ進める手順</summary>
        public static ReconcilePlan PlanRedo(HistoryEntry entry, IEnumerable<PlacementState> current) => PlanFor(entry, current, entry.After);

        private static ReconcilePlan PlanFor(HistoryEntry entry, IEnumerable<PlacementState> current, IEnumerable<PlacementState> target)
        {
            var ids = entry.Ids;
            return Plan(current.Where(s => ids.Contains(s.Id)), target);
        }

        /// <summary>
        /// target に無い Id は消し、current に無い Id は作る。.menu が変わった Id は消してから作り直し、
        /// ほかの値が変わった Id は更新する。Id は current と target のそれぞれで重複しないこと
        /// </summary>
        public static ReconcilePlan Plan(IEnumerable<PlacementState> current, IEnumerable<PlacementState> target)
        {
            var plan = new ReconcilePlan();
            var currentById = current.ToDictionary(s => s.Id);
            var targetIds = new HashSet<int>();
            foreach (var goal in target)
            {
                targetIds.Add(goal.Id);
                if (!currentById.TryGetValue(goal.Id, out var now))
                {
                    plan.Creates.Add(goal);
                }
                else if (!string.Equals(now.MenuPath, goal.MenuPath, StringComparison.OrdinalIgnoreCase))
                {
                    plan.Deletes.Add(goal.Id);
                    plan.Creates.Add(goal);
                }
                else if (!now.SameAs(goal))
                {
                    plan.Updates.Add(goal);
                }
            }
            plan.Deletes.AddRange(currentById.Keys.Where(id => !targetIds.Contains(id)));
            return plan;
        }

        /// <summary>before から after までに変わった配置だけを記録する。何も変わっていなければ null</summary>
        public static HistoryEntry Diff(string label, IEnumerable<PlacementState> before, IEnumerable<PlacementState> after)
        {
            var beforeById = before.ToDictionary(s => s.Id);
            var afterById = after.ToDictionary(s => s.Id);
            var changed = new HashSet<int>();
            foreach (var pair in beforeById)
            {
                if (!afterById.TryGetValue(pair.Key, out var now) || !now.SameAs(pair.Value))
                    changed.Add(pair.Key);
            }
            foreach (var id in afterById.Keys)
            {
                if (!beforeById.ContainsKey(id))
                    changed.Add(id);
            }
            if (changed.Count == 0)
                return null;
            return new HistoryEntry(label,
                beforeById.Values.Where(s => changed.Contains(s.Id)).Select(s => s.Clone()).ToArray(),
                afterById.Values.Where(s => changed.Contains(s.Id)).Select(s => s.Clone()).ToArray());
        }
    }

    /// <summary>Undo と Redo の積み上げ。上限を超えたら古いものから捨てる</summary>
    public sealed class PlacementHistory
    {
        public const int Capacity = 100;

        private readonly List<HistoryEntry> _undo = new List<HistoryEntry>();
        private readonly List<HistoryEntry> _redo = new List<HistoryEntry>();

        public int UndoCount => _undo.Count;
        public int RedoCount => _redo.Count;

        /// <summary>新しい操作を積む。Redo の分は捨てる</summary>
        public void Push(HistoryEntry entry)
        {
            _undo.Add(entry);
            if (_undo.Count > Capacity)
                _undo.RemoveAt(0);
            _redo.Clear();
        }

        /// <summary>戻す操作を取り出して Redo 側へ移す。無ければ null。呼び出し側は Before へ戻す</summary>
        public HistoryEntry TakeUndo() => Move(_undo, _redo);

        /// <summary>やり直す操作を取り出して Undo 側へ移す。無ければ null。呼び出し側は After へ進める</summary>
        public HistoryEntry TakeRedo() => Move(_redo, _undo);

        public void Clear()
        {
            _undo.Clear();
            _redo.Clear();
        }

        private static HistoryEntry Move(List<HistoryEntry> from, List<HistoryEntry> to)
        {
            if (from.Count == 0)
                return null;
            var entry = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(entry);
            return entry;
        }
    }
}
