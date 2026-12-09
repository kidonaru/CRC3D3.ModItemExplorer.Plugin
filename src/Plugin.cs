using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using COM3D2.MotionTimelineEditor;
using UnityEngine.SceneManagement;

namespace CRC3D3.ModItemExplorer.Plugin
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        private PluginConfigStore _config;

        internal static Plugin Instance { get; private set; }

        /// <summary>Start より前と OnDestroy の後は null</summary>
        public static ModLibrary Library { get; private set; }
        /// <summary>Start より前と OnDestroy の後は null</summary>
        public static PlacementManager Placements { get; private set; }
        /// <summary>BepInEx\plugins\CRC3D3.ModItemExplorer.Plugin\Presets</summary>
        public static PresetStore Presets { get; private set; }

        private void Awake()
        {
            Log = Logger;
            Instance = this;
            MTEUtils.logOutput = WriteMteLog;
            _config = new PluginConfigStore(Path.Combine(Paths.ConfigPath, MyPluginInfo.PLUGIN_GUID + ".xml"), Log.LogWarning);
            Log.LogInfo($"{MyPluginInfo.PLUGIN_NAME} v{MyPluginInfo.PLUGIN_VERSION} を読み込みました");
        }

        private void Start()
        {
            var cachePath = Path.Combine(Paths.CachePath, MyPluginInfo.PLUGIN_GUID, "menu.cache");
            Library = new ModLibrary(ModRoots, cachePath, Log.LogWarning);
            Library.CatalogChanged += () =>
                Log.LogInfo($"Mod の一覧を作りました: {Library.Catalog.Items.Count} 件 (索引 {Library.Index.FileCount} ファイル)");
            Library.Reload();
            Placements = new PlacementManager(Library);
            Presets = new PresetStore(Path.Combine(Paths.PluginPath, MyPluginInfo.PLUGIN_GUID, "Presets"));
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void Update()
        {
            Library?.Update();
            RuntimeChecks.Tick();
        }

        private void LateUpdate()
        {
            Placements?.LateUpdate();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Placements?.Dispose();
            Placements = null;
            Library?.Dispose();
            Library = null;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                Placements?.Clear();
        }

        /// <summary>&lt;GameDir&gt;\Mod (無ければ作る) と設定の追加パス</summary>
        private IReadOnlyList<string> ModRoots()
        {
            var modDir = Path.Combine(Paths.GameRootPath, "Mod");
            try
            {
                Directory.CreateDirectory(modDir);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Log.LogWarning($"Mod フォルダーを作れませんでした: {modDir} ({e.Message})");
            }
            var roots = new List<string> { modDir };
            foreach (var root in _config.Config.extraModRoots)
            {
                if (!string.IsNullOrWhiteSpace(root))
                    roots.Add(root.Trim());
            }
            return roots;
        }

        private static void WriteMteLog(MTEUtils.LogLevel level, string message, Exception e)
        {
            switch (level)
            {
                case MTEUtils.LogLevel.Exception:
                    Log.LogError(e);
                    break;
                case MTEUtils.LogLevel.Error:
                    Log.LogError(message);
                    break;
                case MTEUtils.LogLevel.Warning:
                    Log.LogWarning(message);
                    break;
                default:
                    Log.LogInfo(message);
                    break;
            }
        }
    }
}
