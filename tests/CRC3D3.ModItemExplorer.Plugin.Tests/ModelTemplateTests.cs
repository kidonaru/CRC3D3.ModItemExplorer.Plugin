using System.IO;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class ModelTemplateTests
    {
        private static readonly string[] Models = { "子1", "別の親", "孫", "親", "子2" };

        private static string Parent(string model) => model switch
        {
            "子1" or "子2" => "親",
            "孫" => "子1",
            _ => null,
        };

        [Fact]
        public void ListsDescendantsImmediatelyAfterParentWithDepth()
        {
            var rows = ModelHierarchy.Rows(Models, Parent);
            Assert.Equal(new[] { ("別の親", 0, -1, false), ("親", 0, -1, true), ("子1", 1, 1, true),
                ("孫", 2, 2, false), ("子2", 1, 1, false) }, rows);
        }

        [Fact]
        public void ExpandingParentPreservesNestedFoldAndIncludesHiddenPartsInTemplate()
        {
            var collapsed = new System.Collections.Generic.HashSet<string> { "親", "子1" };
            var rows = ModelHierarchy.Rows(Models, Parent, collapsed: collapsed);
            Assert.Equal(new[] { ("別の親", 0, -1, false), ("親", 0, -1, true) }, rows);
            collapsed.Remove("親");
            rows = ModelHierarchy.Rows(Models, Parent, collapsed: collapsed);
            Assert.Equal(new[] { ("別の親", 0, -1, false), ("親", 0, -1, true),
                ("子1", 1, 1, true), ("子2", 1, 1, false) }, rows);
            Assert.Equal(4, ModelHierarchy.Rows(Models, Parent, "親").Count);
        }

        [Fact]
        public void SavesOnlySelectedBranchAndDoesNotOverwriteIt()
        {
            using var dir = new TempDir();
            var path = dir.Combine("親子.xml");
            var template = new ModelTemplate();
            foreach (var (name, _, parentIndex, _) in ModelHierarchy.Rows(Models, Parent, "子1"))
            {
                template.parts.Add(new ModelTemplate.Part
                {
                    parentIndex = parentIndex,
                    model = new ModelPlacementPresetItem { fileName = name, posX = 1.5f },
                });
            }
            template.Save(path);
            Assert.Throws<IOException>(() => new ModelTemplate().Save(path));
            var parts = ModelTemplate.Read(path).parts;
            Assert.Equal(2, parts.Count);
            Assert.Equal(("子1", -1), (parts[0].model.fileName, parts[0].parentIndex));
            Assert.Equal(("孫", 0, 1.5f), (parts[1].model.fileName, parts[1].parentIndex, parts[1].model.posX));
        }

        [Fact]
        public void RejectsSelfParentingOnLoad()
        {
            using var dir = new TempDir();
            var path = dir.Combine("循環.xml");
            var item = new ModelPlacementPresetItem { fileName = "台.menu" };
            var template = new ModelTemplate();
            template.parts.Add(new ModelTemplate.Part { parentIndex = -1, model = item });
            template.parts.Add(new ModelTemplate.Part { parentIndex = 1, model = item });
            template.Save(path);
            Assert.Throws<InvalidDataException>(() => ModelTemplate.Read(path));
        }
    }
}
