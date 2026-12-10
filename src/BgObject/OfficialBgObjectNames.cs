using System;
using System.Collections.Generic;
using System.Linq;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public struct OfficialPrize
    {
        public int id;
        public string assetName;
        public string displayName;
        public string category;
    }

    public static class OfficialBgObjectNames
    {
        private const string PropMarker = "odogu";

        private const string OtherCategory = "その他";

        private static readonly string[] KeyPrefixes = { "crc_odogu_", "odogu_" };

        private static readonly char[] TokenSeparators = { '_', ' ' };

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

        public static List<BgObjectInfo> CreateInfoList(IEnumerable<string> keys, IEnumerable<OfficialPrize> prizes)
        {
            var prizeMap = new Dictionary<string, OfficialPrize>(StringComparer.OrdinalIgnoreCase);
            foreach (var prize in prizes.OrderBy(prize => prize.id))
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
