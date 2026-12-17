using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class ComPrefabCatalogTests
    {
        [Theory]
        [InlineData("Sky", true)]
        [InlineData("sky002", true)]
        [InlineData("ER_Sky_Night", true)]
        [InlineData("WBeach_SkyNight", true)]
        [InlineData("Campsite_Cloud", true)]
        [InlineData("Park_Cloud01", true)]
        [InlineData("WBeach_Trans_Cloud_001", true)]
        [InlineData("Park_Sun&Moon", true)]
        [InlineData("WBeach_Trans_TableShadowSunset", false)]
        [InlineData("OpenCafe001", false)]
        [InlineData("Whisky", false)]
        public void IdentifiesSkyMeshes(string name, bool expected)
        {
            Assert.Equal(expected, ComPrefabCatalog.IsSkyPart(name));
        }

        [Fact]
        public void ExplicitDirectoryTakesPriority()
        {
            var path = ComPrefabCatalog.ResolveDirectory(@"D:\Games\COM3D2", _ => @"E:\COM3D2");
            Assert.Equal(@"D:\Games\COM3D2", path);
        }

        [Fact]
        public void AutomaticDirectoryPrefers25AndFallsBackTo2()
        {
            string ReadPath(string key) => key.EndsWith("3D2.5") ? @"E:\COM3D2_5" : @"D:\COM3D2";
            Assert.Equal(@"E:\COM3D2_5", ComPrefabCatalog.ResolveDirectory("", ReadPath));
            Assert.Equal(@"D:\COM3D2", ComPrefabCatalog.ResolveDirectory("  ",
                key => key.EndsWith("3D2") ? @"D:\COM3D2" : null));
        }

        [Fact]
        public void MissingRegistrationReturnsEmptyDirectory()
        {
            var path = ComPrefabCatalog.ResolveDirectory("", _ => null);
            Assert.Empty(path);
        }
    }
}
