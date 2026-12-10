using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class OfficialBgObjectNamesTests
    {
        private static readonly string[] Categories =
        {
            "料理", "飲み物", "デザート", "カプセルトイ", "クレーン", "射的",
            "ボウリング", "ライブステージ", "NEI", "照明", "その他",
        };

        /// <summary>実機で Bg カタログから集めた小道具の全キー (docs/experiments/official-objects/probe_odogu.tsv)</summary>
        private static List<string> PropKeys() => ReadSurvey("probe_odogu.tsv").Select(c => c[0]).ToList();

        private static List<string> StageKeys() => ReadSurvey("probe_stage.tsv").Select(c => c[0]).ToList();

        /// <summary>景品データの全行を id 順に (docs/experiments/official-objects/gachapon.tsv)</summary>
        private static List<OfficialPrize> Prizes() => ReadSurvey("gachapon.tsv")
            .Select(c => new OfficialPrize { displayName = c[1], assetName = c[2], category = c[3] })
            .ToList();

        private static IEnumerable<string[]> ReadSurvey(string fileName)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "docs", "experiments", "official-objects")))
            {
                dir = dir.Parent;
            }
            Assert.NotNull(dir);
            var path = Path.Combine(dir.FullName, "docs", "experiments", "official-objects", fileName);
            return File.ReadAllLines(path).Where(l => l.Length > 0).Select(l => l.Split('\t'));
        }

        private static Dictionary<string, BgObjectInfo> ByKey(List<BgObjectInfo> infos)
            => infos.ToDictionary(i => i.officialAssetName, StringComparer.Ordinal);

        [Fact]
        public void EveryPropKeyBecomesOneItemInAKnownCategory()
        {
            var keys = PropKeys();

            var infos = OfficialBgObjectNames.CreateInfoList(keys, Prizes());

            Assert.Equal(266, keys.Count);
            Assert.Equal(keys, infos.Select(i => i.officialAssetName));
            Assert.All(infos, i => Assert.False(string.IsNullOrWhiteSpace(i.name)));
            Assert.All(infos, i => Assert.Contains(i.category, Categories));
        }

        [Fact]
        public void StagesAreLeftOutAndKeysFromBothCatalogsAreMerged()
        {
            var bg = StageKeys().Concat(PropKeys());
            var bg2 = PropKeys().Take(14).Select(k => k.ToUpperInvariant());

            var infos = OfficialBgObjectNames.CreateInfoList(bg.Concat(bg2), Prizes());

            Assert.Equal(PropKeys(), infos.Select(i => i.officialAssetName));
        }

        [Fact]
        public void PrizeNameAndCategoryWinMatchingAssetNameIgnoringCase()
        {
            var infos = ByKey(OfficialBgObjectNames.CreateInfoList(PropKeys(), Prizes()));

            Assert.Equal("純真で健気な妹系", infos["crc_odogu_sdacsta_junshin"].name);
            Assert.Equal("カプセルトイ", infos["crc_odogu_sdacsta_junshin"].category);
            Assert.Equal("ネコぐるみ", infos["crc_odogu_craneprize_nuigurumicat"].name);
            Assert.Equal("クレーン", infos["crc_odogu_craneprize_nuigurumicat"].category);
        }

        [Fact]
        public void FirstPrizeRowWinsWhenRowsShareAnAsset()
        {
            var infos = ByKey(OfficialBgObjectNames.CreateInfoList(PropKeys(), Prizes()));

            Assert.Equal("強か", infos["crc_odogu_sdacsta_shitataka"].name);
            Assert.Equal("カプセルトイ", infos["crc_odogu_sdacsta_shitataka"].category);
        }

        [Fact]
        public void KeysWithoutPrizeUseTheKeyWithoutPrefixAndTheCategoryOfItsFirstWord()
        {
            var infos = ByKey(OfficialBgObjectNames.CreateInfoList(PropKeys(), Prizes()));

            Assert.Equal("cooking_karaage", infos["crc_odogu_cooking_karaage"].name);
            Assert.Equal("料理", infos["crc_odogu_cooking_karaage"].category);
            Assert.Equal("クレーン", infos["crc_odogu_craneprize_figuremuku"].category);
            Assert.Equal("capsuletoy variant", infos["odogu_capsuletoy variant"].name);
            Assert.Equal("カプセルトイ", infos["odogu_capsuletoy variant"].category);
            Assert.Equal("streetlight _lighton", infos["crc_odogu_streetlight _lighton"].name);
            Assert.Equal("照明", infos["crc_odogu_streetlight _lighton"].category);
            Assert.Equal("照明", infos["crc_odogu_beam"].category);
            Assert.Equal("射的", infos["odogu_shooting_handgun_main001"].category);
            Assert.Equal("NEI", infos["crc_odogu_nei_guitarist"].category);
            Assert.Equal("その他", infos["crc_odogu_bouquet"].category);
        }
    }
}
