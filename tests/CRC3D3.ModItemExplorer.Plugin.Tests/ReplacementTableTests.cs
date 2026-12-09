using System.Collections.Generic;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    /// <summary>
    /// ModelPlacementHistory と同じ組み方で、配置の項目は配置したときのものを指したまま、
    /// Undo と Redo で作り直した配置に後の操作が届くことを確かめる
    /// </summary>
    public class ReplacementTableTests
    {
        private sealed class Placement
        {
            public float x;
            public bool alive = true;
        }

        private sealed class Scene
        {
            public readonly ModelPlacementUndoStack stack = new ModelPlacementUndoStack(100);
            public readonly ReplacementTable<Placement> replacements = new ReplacementTable<Placement>();
            public readonly List<Placement> placed = new List<Placement>();

            public Placement Current(Placement registered) => replacements.Resolve(registered);

            public Placement Place()
            {
                var placement = new Placement();
                placed.Add(placement);
                RegisterExistence(placement, created: true);
                return placement;
            }

            public void Delete(Placement placement)
            {
                Remove(placement);
                RegisterExistence(placement, created: false);
            }

            public void Move(Placement placement, float x)
            {
                var before = placement.x;
                placement.x = x;
                stack.Register(
                    "move",
                    () => Current(placement).x = before,
                    () => Current(placement).x = x,
                    () => Current(placement).alive);
            }

            private void RegisterExistence(Placement placement, bool created)
            {
                var state = placement.x;
                var exists = created;
                stack.Register(
                    created ? "place" : "delete",
                    created ? (System.Action)Destroy : Restore,
                    created ? (System.Action)Restore : Destroy);

                void Restore()
                {
                    if (exists)
                    {
                        return;
                    }
                    var restored = new Placement { x = state };
                    placed.Add(restored);
                    replacements.Replace(Current(placement), restored);
                    exists = true;
                }

                void Destroy()
                {
                    if (!exists)
                    {
                        return;
                    }
                    Remove(Current(placement));
                    exists = false;
                }
            }

            private void Remove(Placement placement)
            {
                placement.alive = false;
                placed.Remove(placement);
            }
        }

        [Fact]
        public void RedoAfterRecreatingAPlacementAppliesTheLaterMove()
        {
            var scene = new Scene();
            var placement = scene.Place();
            scene.Move(placement, 3f);

            scene.stack.Undo();
            scene.stack.Undo();
            Assert.Empty(scene.placed);

            Assert.Equal("place", scene.stack.Redo());
            Assert.Equal("move", scene.stack.Redo());
            Assert.Equal(3f, Assert.Single(scene.placed).x);
        }

        [Fact]
        public void UndoingAPlacementAfterUndoingItsDeletionRemovesTheRecreatedOne()
        {
            var scene = new Scene();
            var placement = scene.Place();
            scene.Delete(placement);

            scene.stack.Undo();
            Assert.Single(scene.placed);
            scene.stack.Undo();

            Assert.Empty(scene.placed);
        }

        [Fact]
        public void ResolveFollowsRepeatedReplacements()
        {
            var scene = new Scene();
            var placement = scene.Place();
            scene.Move(placement, 1f);
            scene.Move(placement, 2f);

            for (var i = 0; i < 3; i++)
            {
                while (scene.stack.canUndo)
                {
                    scene.stack.Undo();
                }
                while (scene.stack.canRedo)
                {
                    scene.stack.Redo();
                }
            }

            var current = Assert.Single(scene.placed);
            Assert.Same(current, scene.Current(placement));
            Assert.Equal(2f, current.x);
        }
    }
}
