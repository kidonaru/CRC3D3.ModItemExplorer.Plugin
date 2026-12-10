using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class BgObjectItem : ModItemBase
    {
        public BgObjectInfo info { get; set; }

        public override string tag => info?.category ?? "オブジェクト";

        public override Color tagColor =>
            new Color(0.3f, 0.5f, 0.7f, config.tagBGAlpha);

        public override bool canFavorite => true;

        public override Texture2D thum
        {
            get => PluginInfo.BgObjectIconTexture;
            set { }
        }
    }
}
