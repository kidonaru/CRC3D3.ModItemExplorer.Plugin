using System.Collections.Generic;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class ModelPlacementUndoStackTests
    {
        /// <summary>値を書き換える操作を 1 件ずつ積む。項目の undo と redo は前後の値を書き戻す</summary>
        private sealed class Document
        {
            public readonly ModelPlacementUndoStack stack;
            public int value;
            public readonly List<string> log = new List<string>();

            public Document(int capacity)
            {
                stack = new ModelPlacementUndoStack(capacity);
            }

            public void Set(int newValue, System.Func<bool> canApply = null)
            {
                var before = value;
                value = newValue;
                var name = "set " + newValue;
                stack.Register(
                    name,
                    () => { value = before; log.Add("undo " + name); },
                    () => { value = newValue; log.Add("redo " + name); },
                    canApply);
            }
        }

        [Fact]
        public void UndoAndRedoRestoreTheLastOperation()
        {
            var doc = new Document(100);
            doc.Set(1);
            doc.Set(2);

            Assert.Equal("set 2", doc.stack.Undo());
            Assert.Equal(1, doc.value);
            Assert.True(doc.stack.canRedo);

            Assert.Equal("set 2", doc.stack.Redo());
            Assert.Equal(2, doc.value);
            Assert.False(doc.stack.canRedo);
        }

        [Fact]
        public void NothingToUndoOrRedoReturnsNull()
        {
            var doc = new Document(100);

            Assert.False(doc.stack.canUndo);
            Assert.False(doc.stack.canRedo);
            Assert.Null(doc.stack.Undo());
            Assert.Null(doc.stack.Redo());
            Assert.Empty(doc.log);
        }

        [Fact]
        public void RegisteringAfterUndoDropsTheRedoEntries()
        {
            var doc = new Document(100);
            doc.Set(1);
            doc.Set(2);
            doc.stack.Undo();

            doc.Set(3);

            Assert.False(doc.stack.canRedo);
            Assert.Null(doc.stack.Redo());
            Assert.Equal(3, doc.value);
            Assert.Equal("set 3", doc.stack.Undo());
            Assert.Equal(1, doc.value);
        }

        [Fact]
        public void OldestEntriesAreDroppedBeyondCapacity()
        {
            var doc = new Document(2);
            doc.Set(1);
            doc.Set(2);
            doc.Set(3);

            Assert.Equal("set 3", doc.stack.Undo());
            Assert.Equal("set 2", doc.stack.Undo());
            Assert.Null(doc.stack.Undo());
            Assert.Equal(1, doc.value);
        }

        [Fact]
        public void UndoSkipsAndDropsEntriesThatCannotApply()
        {
            var doc = new Document(100);
            var alive = true;
            doc.Set(1);
            doc.Set(2, () => alive);
            doc.Set(3);
            alive = false;

            Assert.Equal("set 3", doc.stack.Undo());
            Assert.Equal("set 1", doc.stack.Undo());

            Assert.Equal(0, doc.value);
            Assert.DoesNotContain("undo set 2", doc.log);
            Assert.False(doc.stack.canUndo);

            alive = true;
            Assert.Equal("set 1", doc.stack.Redo());
            Assert.Equal("set 3", doc.stack.Redo());
            Assert.DoesNotContain("redo set 2", doc.log);
        }

        [Fact]
        public void RedoSkipsAndDropsEntriesThatCannotApply()
        {
            var doc = new Document(100);
            var alive = true;
            doc.Set(1);
            doc.Set(2, () => alive);
            doc.stack.Undo();
            doc.stack.Undo();
            alive = false;

            Assert.Equal("set 1", doc.stack.Redo());
            Assert.Null(doc.stack.Redo());

            Assert.Equal(1, doc.value);
            Assert.DoesNotContain("redo set 2", doc.log);
        }
    }
}
