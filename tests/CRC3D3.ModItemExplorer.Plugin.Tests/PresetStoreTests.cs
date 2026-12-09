using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class PresetStoreTests
    {
        private static int Bits(float f) => BitConverter.SingleToInt32Bits(f);

        private static PlacementState Attached()
        {
            return new PlacementState
            {
                Id = 7,
                MenuPath = "choker_i_.menu",
                DisplayName = "チョーカー <&>",
                Visible = false,
                Position = new Vector3(1f / 3f, -0f, 1.401298E-45f),
                Rotation = new Quaternion(0.123456789f, -0.4082483f, 0.5773503f, 0.6962457f),
                Scale = new Vector3(float.MaxValue, 1e-30f, 0.1f),
                AttachCharacterGuid = "b3fef062-123d-4662-8200-cd2e88a4b21c",
                AttachBoneName = "Bip01 Head",
                BonePosition = new Vector3(24.73f, 1.4935f, -120.697f),
                BoneRotation = new Quaternion(-0.5f, 0.5f, 0.5f, 0.5f),
            };
        }

        private static float[] Floats(PlacementState s) => new[]
        {
            s.Position.x, s.Position.y, s.Position.z,
            s.Rotation.x, s.Rotation.y, s.Rotation.z, s.Rotation.w,
            s.Scale.x, s.Scale.y, s.Scale.z,
            s.BonePosition.x, s.BonePosition.y, s.BonePosition.z,
            s.BoneRotation.x, s.BoneRotation.y, s.BoneRotation.z, s.BoneRotation.w,
        };

        [Fact]
        public void SaveThenLoad_RestoresEveryValueBitForBit()
        {
            using var t = new TempDir();
            var store = new PresetStore(t.Combine("Presets"));
            var world = HistoryTests.State(2, "lamp.menu", 0.1f);
            var saved = new[] { Attached(), world };

            Assert.Null(store.Save("部屋", saved));
            var loaded = store.Load("部屋", out var error);

            Assert.Null(error);
            Assert.Equal(2, loaded.Length);
            foreach (var (expected, actual) in saved.Zip(loaded))
            {
                Assert.True(expected.SameAs(actual));
                Assert.Equal(Floats(expected).Select(Bits), Floats(actual).Select(Bits));
            }
            Assert.Null(loaded[1].AttachCharacterGuid);
            Assert.Null(loaded[1].AttachBoneName);
        }

        [Fact]
        public void File_HoldsVersionAndQuaternionComponents_NotEulerAngles()
        {
            using var t = new TempDir();
            var store = new PresetStore(t.Combine("Presets"));

            store.Save("a", new[] { Attached() });
            var xml = File.ReadAllText(t.Combine(@"Presets\a.xml"));

            Assert.Contains("<Version>1</Version>", xml);
            Assert.Contains("<MenuPath>choker_i_.menu</MenuPath>", xml);
            Assert.Contains("<w>", xml);
            Assert.DoesNotContain("eulerAngles", xml);
        }

        [Fact]
        public void Overwrite_ReplacesContent_AndLeavesNoTemporaryFile()
        {
            using var t = new TempDir();
            var store = new PresetStore(t.Combine("Presets"));
            store.Save("a", new[] { HistoryTests.State(1) });

            store.Save("a", new[] { HistoryTests.State(1), HistoryTests.State(2) });

            Assert.Equal(2, store.Load("a", out _).Length);
            Assert.Equal(new[] { "a.xml" }, Directory.GetFiles(t.Combine("Presets")).Select(Path.GetFileName));
        }

        [Fact]
        public void Names_AreSortedWithoutExtension_AndEmptyWhenFolderMissing()
        {
            using var t = new TempDir();
            var store = new PresetStore(t.Combine("Presets"));
            Assert.Empty(store.Names());

            store.Save("b", new PlacementState[0]);
            store.Save("A", new PlacementState[0]);
            store.Save("c", new PlacementState[0]);

            Assert.Equal(new[] { "A", "b", "c" }, store.Names());
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData(" lead")]
        [InlineData("a/b")]
        [InlineData(@"..\up")]
        [InlineData("..")]
        [InlineData("what?")]
        public void InvalidNames_AreRejected_WithoutWritingAnything(string name)
        {
            using var t = new TempDir();
            var store = new PresetStore(t.Combine("Presets"));

            Assert.NotNull(store.Save(name, new PlacementState[0]));
            Assert.Null(store.Load(name, out var error));
            Assert.NotNull(error);
            Assert.False(Directory.Exists(t.Combine("Presets")));
        }

        [Fact]
        public void Delete_RemovesThePreset()
        {
            using var t = new TempDir();
            var store = new PresetStore(t.Combine("Presets"));
            store.Save("a", new PlacementState[0]);

            Assert.Null(store.Delete("a"));

            Assert.Empty(store.Names());
        }

        [Fact]
        public void MissingFile_IsAnError()
        {
            using var t = new TempDir();
            Assert.Null(new PresetStore(t.Root).Load("none", out var error));
            Assert.Contains("none", error);
        }

        [Theory]
        [InlineData("<PlacementPreset><Version>2</Version></PlacementPreset>", "版")]
        [InlineData("<PlacementPreset><Version>1</Ver", "読めません")]
        [InlineData("<PlacementPreset><Placements><PlacementState><Id>1</Id><MenuPath>a.menu</MenuPath></PlacementState><PlacementState><Id>1</Id><MenuPath>b.menu</MenuPath></PlacementState></Placements></PlacementPreset>", "重複")]
        [InlineData("<PlacementPreset><Placements><PlacementState><Id>1</Id></PlacementState></Placements></PlacementPreset>", "MenuPath")]
        [InlineData("<PlacementPreset><Placements><PlacementState><Id>0</Id><MenuPath>a.menu</MenuPath></PlacementState></Placements></PlacementPreset>", "Id")]
        [InlineData("<PlacementPreset><Placements><PlacementState><Id>1</Id><MenuPath>a.menu</MenuPath><Rotation><x>0</x><y>0</y><z>0</z><w>0</w></Rotation></PlacementState></Placements></PlacementPreset>", "回転")]
        [InlineData("<PlacementPreset><Placements><PlacementState><Id>1</Id><MenuPath>a.menu</MenuPath><Position><x>NaN</x></Position></PlacementState></Placements></PlacementPreset>", "数ではありません")]
        public void BrokenFiles_AreRejected_WithReason(string xml, string reason)
        {
            using var t = new TempDir();
            t.File(@"Presets\bad.xml", System.Text.Encoding.UTF8.GetBytes(xml));

            Assert.Null(new PresetStore(t.Combine("Presets")).Load("bad", out var error));

            Assert.Contains(reason, error);
        }

        [Fact]
        public void MissingOptionalElements_FallBackToDefaults_AndHalfAttachBecomesWorld()
        {
            using var t = new TempDir();
            t.File(@"Presets\min.xml", System.Text.Encoding.UTF8.GetBytes(
                "<PlacementPreset><Placements><PlacementState><Id>3</Id><MenuPath>a.menu</MenuPath>"
                + "<AttachBoneName>Bip01</AttachBoneName></PlacementState></Placements></PlacementPreset>"));

            var state = new PresetStore(t.Combine("Presets")).Load("min", out var error).Single();

            Assert.Null(error);
            Assert.True(state.Visible);
            Assert.Equal(Quaternion.identity, state.Rotation);
            Assert.Equal(Vector3.one, state.Scale);
            Assert.False(state.IsAttached);
            Assert.Null(state.AttachBoneName);
        }
    }
}
