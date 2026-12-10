using System;
using System.Collections.Generic;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>景品データ (GachaponPrizesData) の 1 行</summary>
    public struct OfficialPrize
    {
        public string assetName;
        public string displayName;
        public string category;
    }

    /// <summary>Bg カタログのキーから、ツリーに出す小道具の名前とカテゴリを決める</summary>
    public static class OfficialBgObjectNames
    {
        private const string PropMarker = "odogu";

        private const string OtherCategory = "その他";

        private static readonly string[] KeyPrefixes = { "crc_odogu_", "odogu_" };

        private static readonly char[] TokenSeparators = { '_', ' ' };

        /// <summary>接頭辞を外したキーの最初の語 → カテゴリ。景品データのカテゴリ名と揃える</summary>
        private static readonly Dictionary<string, string> CategoryByToken =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "cooking", "料理" },
                { "drink", "飲み物" },
                { "dessert", "デザート" },
                { "sdacsta", "カプセルトイ" },
                { "capsuletoy", "カプセルトイ" },
                { "craneprize", "クレーン" },
                { "cranegame", "クレーン" },
                { "shooting", "射的" },
                { "bowlinggame", "ボウリング" },
                { "livestage", "ライブステージ" },
                { "nei", "NEI" },
                { "streetlight", "照明" },
                { "polelight", "照明" },
                { "groundlight", "照明" },
                { "spotlight", "照明" },
                { "beam", "照明" },
            };

        /// <summary>
        /// keys のうち小道具 (odogu を含むもの) を、大小を無視して重複を除いて返す。
        /// prizes は id 順に渡す。同じアセットの行が複数あれば先の行を使う
        /// </summary>
        public static List<BgObjectInfo> CreateInfoList(IEnumerable<string> keys, IEnumerable<OfficialPrize> prizes)
        {
            var prizeMap = new Dictionary<string, OfficialPrize>(StringComparer.OrdinalIgnoreCase);
            foreach (var prize in prizes)
            {
                if (!string.IsNullOrEmpty(prize.assetName) && !prizeMap.ContainsKey(prize.assetName))
                {
                    prizeMap.Add(prize.assetName, prize);
                }
            }

            var result = new List<BgObjectInfo>(512);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in keys)
            {
                if (string.IsNullOrEmpty(key)
                    || key.IndexOf(PropMarker, StringComparison.OrdinalIgnoreCase) < 0
                    || !seen.Add(key))
                {
                    continue;
                }

                var shortName = StripPrefix(key);
                prizeMap.TryGetValue(key, out var prize);
                result.Add(new BgObjectInfo
                {
                    category = !string.IsNullOrEmpty(prize.category) ? prize.category : CategoryOf(shortName),
                    name = !string.IsNullOrEmpty(prize.displayName) ? prize.displayName : shortName,
                    officialAssetName = key,
                });
            }

            return result;
        }

        private static string StripPrefix(string key)
        {
            foreach (var prefix in KeyPrefixes)
            {
                if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return key.Substring(prefix.Length);
                }
            }
            return key;
        }

        private static string CategoryOf(string shortName)
        {
            var token = shortName.Split(TokenSeparators, 2)[0];
            return CategoryByToken.TryGetValue(token, out var category) ? category : OtherCategory;
        }
    }
}
