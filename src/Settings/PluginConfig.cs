using System.Collections.Generic;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>BepInEx\config\CRC3D3.ModItemExplorer.Plugin.xml の中身</summary>
    public class PluginConfig
    {
        public string toggleWindow = "Alt+I";
        /// <summary>&lt;GameDir&gt;\Mod のほかに読む Mod フォルダー</summary>
        public List<string> extraModRoots = new List<string>();
    }
}
