using System.Linq;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class MaterialRulesTests
    {
        private static MaterialRecipe For(string shader, bool crcHasIt = true) => MaterialRules.For(shader, _ => crcHasIt);

        private static string[] Enabled(MaterialRecipe recipe) => recipe.Keywords.Where(k => k.Value).Select(k => k.Key).ToArray();

        [Theory]
        [InlineData("CM3D2/Toony_Lighted_Outline", MaterialRules.MyUrpOutlineShader, MaterialBlend.Opaque, 2000)]
        [InlineData("CM3D2/Toony_Lighted_Outline_Trans", MaterialRules.MyUrpOutlineShader, MaterialBlend.Alpha, 3000)]
        [InlineData("CM3D2/Toony_Lighted_Trans", MaterialRules.MyUrpShader, MaterialBlend.Alpha, 3000)]
        [InlineData("CM3D2/Toony_Lighted_Cutout_AtC", MaterialRules.MyUrpShader, MaterialBlend.Opaque, 2450)]
        [InlineData("CM3D2/Lighted", MaterialRules.MyUrpShader, MaterialBlend.Opaque, 2000)]
        [InlineData("CM3D2/Unlit_Texture_Photo", MaterialRules.MyUrpShader, MaterialBlend.Opaque, 2000)]
        public void ConvertsCm3d2ShadersLikeCrc(string shader, string target, MaterialBlend blend, int queue)
        {
            var recipe = For(shader);

            Assert.Equal(target, recipe.ShaderName);
            Assert.Equal(blend, recipe.Blend);
            Assert.Equal(queue, recipe.RenderQueue);
            Assert.True(recipe.ConvertsLegacyFloats);
            Assert.False(recipe.IsFallback);
        }

        [Fact]
        public void EnablesKeywordsNamedInTheShaderAndDisablesTheRest()
        {
            var recipe = For("CM3D2/Toony_Lighted_Cutout_AtC");

            Assert.Equal(new[] { "_ALPHATEST_ON", "_USE_TOON_RAMP_TEX" }, Enabled(recipe));
            Assert.Equal(4, recipe.Keywords.Count);
            Assert.Equal(new[] { "_USE_LIGHT_MAP_TEX", "_USE_REFLECTION_MAP", "_USE_TOON_RAMP_TEX" },
                Enabled(For("CM3D2/Toony_Lightmap_EzRiflect")));
        }

        [Fact]
        public void CachedPrefabsUseOnlyTheMainTextureAndKeepAlpha()
        {
            Assert.Empty(Enabled(MaterialRules.ForPrefab("CM3D2/Lighted_Lightmap")));
            Assert.Equal(new[] { "_ALPHATEST_ON" }, Enabled(MaterialRules.ForPrefab("CM3D2/Lighted_Cutout_AtC")));
            Assert.Equal(MaterialBlend.Alpha, MaterialRules.ForPrefab("CM3D2/Lighted_Trans").Blend);
        }

        [Fact]
        public void MosaicKeepsTheShaderDefaultQueue()
        {
            var recipe = For("CM3D2/Mosaic");

            Assert.Equal(MaterialRules.MyUrpMosaicShader, recipe.ShaderName);
            Assert.Null(recipe.RenderQueue);
        }

        [Theory]
        [InlineData("Unlit/Texture", 2000)]
        [InlineData("Unlit/Transparent", 3000)]
        [InlineData("Unlit/Transparent Cutout", 3000)]
        public void KeepsUnlitShadersThatCrcHas(string shader, int queue)
        {
            var recipe = For(shader);

            Assert.Equal(shader, recipe.ShaderName);
            Assert.Equal(MaterialBlend.Keep, recipe.Blend);
            Assert.Empty(recipe.Keywords);
            Assert.Equal(queue, recipe.RenderQueue);
            Assert.False(recipe.ConvertsLegacyFloats);
        }

        [Theory]
        [InlineData("Unlit/Color", false)]
        [InlineData("Standard", true)]
        [InlineData("lilToon", true)]
        [InlineData("_NPR/Toon", true)]
        [InlineData("", true)]
        [InlineData(null, true)]
        public void FallsBackToMyUrpForShadersCrcCannotDraw(string shader, bool crcHasIt)
        {
            var recipe = For(shader, crcHasIt);

            Assert.Equal(MaterialRules.MyUrpShader, recipe.ShaderName);
            Assert.True(recipe.IsFallback);
            Assert.Equal(2000, recipe.RenderQueue);
        }

        [Theory]
        [InlineData("_HiPow", 0.001f, "_HiPow", 0f)]
        [InlineData("_HiPow", 50f, "_HiPow", 1f)]
        [InlineData("_HiPow", 100f, "_HiPow", 1f)]
        [InlineData("_ZTest2", 7f, "_ZTest", 8f)]
        [InlineData("_ZTest2", 4f, "_ZTest", 4f)]
        [InlineData("_Shininess", 0.3f, "_Shininess", 0.3f)]
        public void ConvertsLegacyFloats(string name, float value, string expectedName, float expectedValue)
        {
            var (convertedName, convertedValue) = MaterialRules.ConvertLegacyFloat(name, value);

            Assert.Equal(expectedName, convertedName);
            Assert.Equal(expectedValue, convertedValue, 5);
        }

        [Theory]
        [InlineData("skin", UnityEngine.TextureWrapMode.Repeat)]
        [InlineData("sy_cbf_tank", UnityEngine.TextureWrapMode.Repeat)]
        [InlineData("gp03_3100_eye", UnityEngine.TextureWrapMode.Clamp)]
        public void RepeatsTexturesExceptForGp03Materials(string materialName, UnityEngine.TextureWrapMode expected)
        {
            Assert.Equal(expected, MaterialRules.WrapModeOf(materialName));
        }
    }
}
