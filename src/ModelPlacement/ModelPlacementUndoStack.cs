using System;
using System.Collections.Generic;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// 新しく積むと Redo の分を捨て、上限を超えたら古いものから捨てる。
    /// Undo と Redo は、適用できなくなった項目 (canApply が false) を捨てて次の項目を適用する
    /// </summary>
    public class ModelPlacementUndoStack
    {
        private class Entry
        {
            public string description;
            public Action undo;
            public Action redo;
            public Func<bool> canApply;
        }

        private readonly int _capacity;
        private readonly LinkedList<Entry> _undoEntries = new LinkedList<Entry>();
        private readonly Stack<Entry> _redoEntries = new Stack<Entry>();

        public ModelPlacementUndoStack(int capacity)
        {
            _capacity = capacity;
        }

        public bool canUndo => _undoEntries.Count > 0;
        public bool canRedo => _redoEntries.Count > 0;

        public void Clear()
        {
            _undoEntries.Clear();
            _redoEntries.Clear();
        }

        /// <param name="canApply">null なら常に適用できる</param>
        public void Register(string description, Action undo, Action redo, Func<bool> canApply = null)
        {
            _undoEntries.AddLast(new Entry { description = description, undo = undo, redo = redo, canApply = canApply });
            _redoEntries.Clear();
            while (_undoEntries.Count > _capacity)
            {
                _undoEntries.RemoveFirst();
            }
        }

        /// <summary>適用できる項目を 1 件戻し、その説明を返す。戻せる項目が無ければ null</summary>
        public string Undo()
        {
            while (_undoEntries.Count > 0)
            {
                var entry = _undoEntries.Last.Value;
                _undoEntries.RemoveLast();
                if (entry.canApply != null && !entry.canApply())
                {
                    continue;
                }

                entry.undo();
                _redoEntries.Push(entry);
                return entry.description;
            }
            return null;
        }

        /// <summary>適用できる項目を 1 件やり直し、その説明を返す。やり直せる項目が無ければ null</summary>
        public string Redo()
        {
            while (_redoEntries.Count > 0)
            {
                var entry = _redoEntries.Pop();
                if (entry.canApply != null && !entry.canApply())
                {
                    continue;
                }

                entry.redo();
                _undoEntries.AddLast(entry);
                return entry.description;
            }
            return null;
        }
    }
}
