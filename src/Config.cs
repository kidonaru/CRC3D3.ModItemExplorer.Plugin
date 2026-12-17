using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public enum KeyBindType
    {
        PluginToggle,
        OpenExplorer,
        GizmoMove,
        GizmoRotate,
        GizmoScale,
        Undo,
        Redo,
    }

    public enum ModelLayerType
    {
        Default,
        Charactor,
    }

    public enum ItemSortType
    {
        DefaultAsc,
        DefaultDesc,
        NameAsc,
        NameDesc,
        LastWriteAtAsc,
        LastWriteAtDesc,
    }

    public class Config
    {
        public static readonly int CurrentVersion = 1;
        public const int DefaultFlatViewItemCount = 50;

        [XmlAttribute]
        public int version = 0;

        public bool pluginEnabled = true;
        public float keyRepeatTimeFirst = 0.15f;
        public float keyRepeatTime = 1f / 30f;
        public bool useHSVColor = false;
        public bool groupModItemsByMPN = false;
        public int flatViewItemCount = DefaultFlatViewItemCount;
        public int maxItemHistoryCount = 100;
        public bool dumpItemInfo = false;
        public bool setumeiSerch = false;
        public ItemSortType itemSortType = ItemSortType.DefaultAsc;
        public ContentMode contentMode = ContentMode.モデル;
        public GizmoTargetType gizmoTargetType = GizmoTargetType.All;
        public ModelLayerType defaultModelLayerType = ModelLayerType.Default;
        public bool modelSelectHighlight = true;
        public bool modelSnap = true;
        public bool freeCameraEnabled = true;
        /// <summary>ワールドのシーンを読み込むたびに適用する配置プリセット。空なら適用しない</summary>
        public string startupPresetName = "";
        public string com3d2Directory = "";

        public float uiScale = 1f;
        public int windowWidth = 960;
        public int windowHeight = 480;
        public int windowPosX = -1;
        public int windowPosY = -1;
        public int naviWidth = 200;
        public float itemNameBGAlpha = 0.7f;
        public float tagBGAlpha = 0.9f;
        public int modelOperationWindowPosX = -1;
        public int modelOperationWindowPosY = -1;
        public int modelOperationWindowWidth = ModelOperationWindow.MIN_WINDOW_WIDTH;
        public int modelOperationWindowHeight = 420;

        public Color windowHoverColor = new Color(48 / 255f, 48 / 255f, 48 / 255f, 224 / 255f);

        [XmlIgnore]
        public HashSet<string> favoriteItemPathSet = new HashSet<string>();

        [XmlArray("favoriteItemPaths")]
        [XmlArrayItem("value")]
        public string[] favoriteItemPathsXml
        {
            get => favoriteItemPathSet.ToArray();
            set
            {
                if (value == null)
                {
                    return;
                }
                favoriteItemPathSet = new HashSet<string>(value);
            }
        }

        [XmlIgnore]
        public Dictionary<KeyBindType, KeyBind> keyBinds = new Dictionary<KeyBindType, KeyBind>
        {
            { KeyBindType.PluginToggle, new KeyBind("Alt+I") },
            { KeyBindType.OpenExplorer, new KeyBind("Shift") },
            { KeyBindType.GizmoMove, new KeyBind("Z") },
            { KeyBindType.GizmoRotate, new KeyBind("X") },
            { KeyBindType.GizmoScale, new KeyBind("C") },
            { KeyBindType.Undo, new KeyBind("Ctrl+Z") },
            { KeyBindType.Redo, new KeyBind("Ctrl+Y") },
        };

        public struct KeyBindPair
        {
            public string key;
            public string value;
        }

        [XmlElement("keyBind")]
        public KeyBindPair[] keyBindsXml
        {
            get
            {
                var result = new List<KeyBindPair>(keyBinds.Count);
                foreach (var pair in keyBinds)
                {
                    result.Add(new KeyBindPair { key = pair.Key.ToString(), value = pair.Value.ToString() });
                }
                return result.ToArray();
            }
            set
            {
                if (value == null)
                {
                    return;
                }

                foreach (var pair in value)
                {
                    KeyBindType type;
                    if (Enum.TryParse(pair.key, out type))
                    {
                        keyBinds[type] = new KeyBind(pair.value);
                    }
                }
            }
        }

        [XmlIgnore]
        public bool dirty = false;

        public void ConvertVersion()
        {
            version = CurrentVersion;
        }

        public bool GetKey(KeyBindType keyBindType)
        {
            return keyBinds[keyBindType].GetKey();
        }

        public bool GetKeyDown(KeyBindType keyBindType)
        {
            return keyBinds[keyBindType].GetKeyDown();
        }

        public bool IsFavoriteItemPath(string itemPath)
        {
            if (string.IsNullOrEmpty(itemPath))
            {
                return false;
            }
            return favoriteItemPathSet.Contains(itemPath);
        }

        public void SetFavoriteItemPath(string itemPath, bool isFavorite)
        {
            if (string.IsNullOrEmpty(itemPath))
            {
                return;
            }
            if (isFavorite)
            {
                favoriteItemPathSet.Add(itemPath);
            }
            else
            {
                favoriteItemPathSet.Remove(itemPath);
            }
            dirty = true;
        }
    }
}

