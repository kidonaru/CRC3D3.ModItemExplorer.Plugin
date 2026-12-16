using System.Collections.Generic;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class ModelPlacementType
    {
        public const string Mod = "Mod";
        public const string Prefab = "Prefab";
        public const string Directory = "Directory";
    }

    public class ModelPlacementPresetItem
    {
        public string fileName;

        /// <summary>.menu のフルパス。null なら fileName で Mod フォルダーから探す</summary>
        public string filePath;

        public string type = ModelPlacementType.Mod;
        public string directoryName;

        public int group;
        public bool visible = true;
        [System.ComponentModel.DefaultValue(false)]
        public bool skyVisible;
        [System.ComponentModel.DefaultValue(true)]
        public bool collisionEnabled = true;

        public float posX, posY, posZ;
        public float rotX, rotY, rotZ;
        public float sclX = 1f, sclY = 1f, sclZ = 1f;

        /// <summary>アタッチ先メイドの guid。null か空なら未アタッチ</summary>
        public string attachMaidGuid = null;

        /// <summary>アタッチ先ボーン名。null/空 は未アタッチ</summary>
        public string attachBoneName = null;

        /// <summary>
        /// アタッチ先モデルの名前。null/空 はモデルへのアタッチなし。
        /// 指定時は attachBoneName を親モデル内のボーン名 (空なら原点) として読む
        /// </summary>
        public string attachModelName = null;

        /// <summary>UnspecifiedLayer なら設定の既定レイヤーで復元する</summary>
        public int layer = UnspecifiedLayer;

        public const int UnspecifiedLayer = -1;
    }

    /// <summary>XmlSerializer でそのまま保存する</summary>
    public class ModelPlacementPreset
    {
        public const int CurrentVersion = 4;

        /// <summary>これ未満の version はアタッチ先を復元できない</summary>
        public const int AttachGuidVersion = 2;

        public int version = CurrentVersion;
        public List<ModelPlacementPresetItem> items = new List<ModelPlacementPresetItem>();
    }
}
