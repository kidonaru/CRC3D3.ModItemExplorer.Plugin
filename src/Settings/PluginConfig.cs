using System.Collections.Generic;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>どの配置にギズモを出すか</summary>
    public enum GizmoVisibility
    {
        Hidden,
        Selected,
        All,
    }

    /// <summary>BepInEx\config\CRC3D3.ModItemExplorer.Plugin.xml の中身</summary>
    public class PluginConfig
    {
        public string toggleWindow = ToggleKeyRule.DefaultKey;
        /// <summary>&lt;GameDir&gt;\Mod のほかに読む Mod フォルダー</summary>
        public List<string> extraModRoots = new List<string>();
        public GizmoVisibility gizmoVisibility = GizmoVisibility.All;
        public string gizmoMoveKey = "Z";
        public string gizmoRotateKey = "X";
        public string gizmoScaleKey = "C";
    }
}
