using System;
using System.IO;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class PluginUtils
    {
        public static readonly string UserDataPath = BepInEx.Paths.ConfigPath;

        public static string ConfigPath
        {
            get => MTEUtils.CombinePaths(UserDataPath, PluginInfo.PluginName + ".xml");
        }

        public static string CacheDirPath
        {
            get
            {
                var path = MTEUtils.CombinePaths(BepInEx.Paths.CachePath, PluginInfo.PluginName);
                Directory.CreateDirectory(path);
                return path;
            }
        }

        public static string MenuCachePath
        {
            get => MTEUtils.CombinePaths(CacheDirPath, "MenuCache.dat");
        }

        public static string ItemHistoryPath
        {
            get => MTEUtils.CombinePaths(UserDataPath, PluginInfo.PluginName + "_History.xml");
        }

        public static string PluginConfigDirPath
        {
            get
            {
                var path = MTEUtils.CombinePaths(UserDataPath, PluginInfo.PluginName);
                if (!Directory.Exists(path))
                {
                    Directory.CreateDirectory(path);
                }

                return path;
            }
        }

        public static string ModelPresetDirPath
        {
            get
            {
                var path = MTEUtils.CombinePaths(PluginConfigDirPath, "ModelPresets");
                if (!Directory.Exists(path))
                {
                    Directory.CreateDirectory(path);
                }

                return path;
            }
        }
    }
}