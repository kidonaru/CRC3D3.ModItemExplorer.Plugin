using System;
using System.Collections.Generic;
using System.Linq;
using COM3D2.MotionTimelineEditor;
using CRC.Database;
using WfSystem.Catalog;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>ゲームの Bg カタログにある小道具を列挙する</summary>
    public static class OfficialBgObjectLoader
    {
        /// <summary>PrepareOnMainThread で作った一覧。ワーカーはこちらだけを読む</summary>
        private static List<BgObjectInfo> _snapshot = new List<BgObjectInfo>();

        /// <summary>ワーカー用の控えを作る。メインスレッドから呼ぶ</summary>
        public static void PrepareOnMainThread()
        {
            try
            {
                _snapshot = OfficialBgObjectNames.CreateInfoList(EnumerateBgKeys(), LoadPrizes());
            }
            catch (Exception e)
            {
                MTEUtils.LogWarning("公式の小道具の一覧の読み込みに失敗しました。");
                MTEUtils.LogException(e);
            }
        }

        /// <summary>PrepareOnMainThread で作った一覧を返す。ワーカーから呼んでよい</summary>
        public static List<BgObjectInfo> LoadAll()
        {
            return _snapshot;
        }

        private static List<string> EnumerateBgKeys()
        {
            var keys = new List<string>(512);
            var catalogs = GameResource.AssetManager.locationMap?.catalogs;
            if (catalogs == null)
            {
                return keys;
            }

            foreach (var catalog in catalogs.OfType<AssetBundleCatalog>())
            {
                if (catalog.catalogType != CatalogType.Bg || catalog.items == null)
                {
                    continue;
                }
                keys.AddRange(catalog.items.Select(item => item.name));
            }
            return keys;
        }

        private static List<OfficialPrize> LoadPrizes()
        {
            return GachaponPrizesData.Deserialize().prizess.AllDataMap.Values
                .OrderBy(prize => prize.id)
                .Select(prize => new OfficialPrize
                {
                    assetName = prize.assetName,
                    displayName = prize.displayName,
                    category = prize.category,
                })
                .ToList();
        }
    }
}
