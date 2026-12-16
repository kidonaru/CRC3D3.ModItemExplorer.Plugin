using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class ModFileIndexTests
    {
        private static ModFileIndex Build(List<string> warnings, params string[] roots)
        {
            return ModFileIndexBuilder.Build(roots, warnings.Add);
        }

        [Fact]
        public void LookupIgnoresCase()
        {
            using var t = new TempDir();
            var path = t.File(@"Mod\Hat\Hat_Red.TEX");

            var index = Build(new List<string>(), t.Combine("Mod"));

            Assert.Equal(path, index.Resolve("hat_red.tex", null));
            Assert.Equal(new[] { path }, index.PathsOf("HAT_RED.tex"));
            Assert.Null(index.Resolve("missing.tex", null));
            Assert.Empty(index.PathsOf("missing.tex"));
        }

        [Fact]
        public void CandidatesAreSortedIgnoringCase()
        {
            using var t = new TempDir();
            var c = t.File(@"Mod\c\x.tex");
            var a = t.File(@"Mod\A\x.tex");
            var b = t.File(@"Mod\b\X.tex");

            var index = Build(new List<string>(), t.Combine("Mod"));

            Assert.Equal(new[] { a, b, c }, index.PathsOf("x.tex"));
            Assert.Equal(a, index.Resolve("x.tex", null));
        }

        [Fact]
        public void Resolve_PrefersLongestDirectoryPrefixOfNearDirectory()
        {
            using var t = new TempDir();
            var top = t.File(@"Mod\toon.tex");
            var dress = t.File(@"Mod\dress\red\toon.tex");
            var hat = t.File(@"Mod\hat\toon.tex");

            var index = Build(new List<string>(), t.Combine("Mod"));

            Assert.Equal(dress, index.Resolve("toon.tex", t.Combine(@"Mod\dress\red\model")));
            Assert.Equal(dress, index.Resolve("toon.tex", t.Combine(@"MOD\DRESS")));
            Assert.Equal(hat, index.Resolve("toon.tex", t.Combine(@"Mod\hat")));
            Assert.Equal(top, index.Resolve("toon.tex", t.Combine("Mod")));
        }

        [Fact]
        public void Resolve_ComparesWholeFolderNames()
        {
            using var t = new TempDir();
            var dress1 = t.File(@"Mod\dress1\x.tex");
            t.File(@"Mod\dress10\x.tex");

            var index = Build(new List<string>(), t.Combine("Mod"));

            Assert.Equal(dress1, index.Resolve("x.tex", t.Combine(@"Mod\dress1\sub")));
        }

        [Fact]
        public void Resolve_SameFolderBeatsSubfolder()
        {
            using var t = new TempDir();
            t.File(@"Mod\hat\a\toon.tex");
            var same = t.File(@"Mod\hat\toon.tex");

            var index = Build(new List<string>(), t.Combine("Mod"));

            Assert.Equal(same, index.Resolve("toon.tex", t.Combine(@"Mod\hat")));
        }

        [Fact]
        public void Resolve_TieGoesToFirstInSortedOrder()
        {
            using var t = new TempDir();
            var a = t.File(@"Mod\a\x.tex");
            t.File(@"Mod\b\x.tex");

            var index = Build(new List<string>(), t.Combine("Mod"));

            Assert.Equal(a, index.Resolve("x.tex", t.Combine(@"Mod\c")));
        }

        [Fact]
        public void FilesWithExtension_MatchesIgnoringCase()
        {
            using var t = new TempDir();
            var m1 = t.File(@"Mod\a.menu");
            var m2 = t.File(@"Mod\sub\B.MENU");
            t.File(@"Mod\a.model");
            t.File(@"Mod\a.menu.bak");

            var index = Build(new List<string>(), t.Combine("Mod"));

            Assert.Equal(new[] { m1, m2 }.OrderBy(p => p), index.FilesWithExtension(".menu").OrderBy(p => p));
        }

        [Fact]
        public void SwitchingCom3d2DirectorySwitchesOnlyItsModFiles()
        {
            using var t = new TempDir();
            var local = t.File(@"CRC\Mod\local.menu");
            var first = t.File(@"COM3D2\Mod\hat\hat.menu");
            var second = t.File(@"COM3D2.5\Mod\hat\hat.menu");
            t.File(@"COM3D2\outside.menu");

            var index = ModFileIndexBuilder.BuildForGames(t.Combine("CRC"), t.Combine("COM3D2"), Assert.Fail);
            Assert.Equal(local, index.Resolve("local.menu", null));
            Assert.Equal(first, index.Resolve("hat.menu", null));
            Assert.Null(index.Resolve("outside.menu", null));

            index = ModFileIndexBuilder.BuildForGames(t.Combine("CRC"), t.Combine("COM3D2.5"), Assert.Fail);
            Assert.Equal(local, index.Resolve("local.menu", null));
            Assert.Equal(new[] { second }, index.PathsOf("hat.menu"));
        }

        [Fact]
        public void MissingCom3d2ModLeavesOnlyLocalMods()
        {
            using var t = new TempDir();
            var local = t.File(@"CRC\Mod\local.menu");
            var com = t.Dir("COM3D2");
            foreach (var path in new[] { "", com })
            {
                var index = ModFileIndexBuilder.BuildForGames(t.Combine("CRC"), path, Assert.Fail);
                Assert.Equal(new[] { local }, index.FilesWithExtension(".menu"));
                Assert.Single(index.Roots);
            }
            Assert.False(Directory.Exists(Path.Combine(com, "Mod")));
        }

        [Fact]
        public void MultipleRoots_AreIndexedTogether()
        {
            using var t = new TempDir();
            var a = t.File(@"Mod\x.tex");
            var b = t.File(@"Extra\x.tex");

            var index = Build(new List<string>(), t.Combine("Mod"), t.Combine("Extra") + @"\");

            Assert.Equal(new[] { t.Combine("Mod"), t.Combine("Extra") }, index.Roots);
            Assert.Equal(new[] { b, a }, index.PathsOf("x.tex"));
        }

        [Fact]
        public void MissingRoot_WarnsAndIsLeftOut()
        {
            using var t = new TempDir();
            t.File(@"Mod\x.tex");
            var warnings = new List<string>();

            var index = Build(warnings, t.Combine("Nope"), t.Combine("Mod"));

            Assert.Equal(new[] { t.Combine("Mod") }, index.Roots);
            Assert.Single(warnings);
        }

        [Fact]
        public void JunctionToOutsideFolder_IsFollowedUnderTheLinkPath()
        {
            using var t = new TempDir();
            t.File(@"Outside\deep\x.tex");
            t.Dir("Mod");
            t.Junction(@"Mod\Linked", t.Combine("Outside"));

            var index = Build(new List<string>(), t.Combine("Mod"));

            Assert.Equal(new[] { t.Combine(@"Mod\Linked\deep\x.tex") }, index.PathsOf("x.tex"));
        }

        [Fact]
        public void JunctionCycle_IsFollowedOnlyOnce()
        {
            using var t = new TempDir();
            var file = t.File(@"Mod\sub\x.tex");
            t.Junction(@"Mod\sub\back", t.Combine("Mod"));

            var warnings = new List<string>();
            var index = Build(warnings, t.Combine("Mod"));

            Assert.Equal(new[] { file }, index.PathsOf("x.tex"));
            Assert.Empty(warnings);
        }

        [Fact]
        public void SameFolderReachedTwice_IsIndexedOnce()
        {
            using var t = new TempDir();
            t.File(@"Shared\x.tex");
            t.Junction(@"Mod\a", t.Combine("Shared"));
            t.Junction(@"Mod\b", t.Combine("Shared"));

            var index = Build(new List<string>(), t.Combine("Mod"), t.Combine("Shared"));

            Assert.Single(index.PathsOf("x.tex"));
        }

        [Fact]
        public void DanglingJunction_WarnsAndIsSkipped()
        {
            using var t = new TempDir();
            var file = t.File(@"Mod\x.tex");
            var target = t.Dir("Gone");
            t.Junction(@"Mod\dangling", target);
            Directory.Delete(target);
            var warnings = new List<string>();

            var index = Build(warnings, t.Combine("Mod"));

            Assert.Equal(new[] { file }, index.PathsOf("x.tex"));
            Assert.Single(warnings);
        }

        [Fact]
        [SupportedOSPlatform("windows")]
        public void UnreadableFolder_WarnsAndIsSkipped()
        {
            using var t = new TempDir();
            var file = t.File(@"Mod\x.tex");
            t.File(@"Mod\locked\y.tex");
            var locked = new DirectoryInfo(t.Combine(@"Mod\locked"));
            var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.ListDirectory, AccessControlType.Deny);
            var acl = locked.GetAccessControl();
            acl.AddAccessRule(rule);
            locked.SetAccessControl(acl);
            try
            {
                var warnings = new List<string>();

                var index = Build(warnings, t.Combine("Mod"));

                Assert.Equal(new[] { file }, index.PathsOf("x.tex"));
                Assert.Empty(index.PathsOf("y.tex"));
                Assert.Single(warnings);
            }
            finally
            {
                acl.RemoveAccessRule(rule);
                locked.SetAccessControl(acl);
            }
        }
    }
}
