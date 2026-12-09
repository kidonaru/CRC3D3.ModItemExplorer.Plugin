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
        private WindowManager _windowManager;
        private KeyBind _toggleKey;
        private bool _isWindowShown;

        internal static Plugin Instance { get; private set; }

        /// <summary>Start より前と OnDestroy の後は null</summary>
        public static ModLibrary Library { get; private set; }
        /// <summary>Start より前と OnDestroy の後は null</summary>
        public static PlacementManager Placements { get; private set; }
        /// <summary>BepInEx\plugins\CRC3D3.ModItemExplorer.Plugin\Presets</summary>
        public static PresetStore Presets { get; private set; }

        /// <summary>ウィンドウを初期化できなければ null</summary>
        internal WindowManager Windows => _windowManager;

        internal bool IsWindowShown
        {
            get => _isWindowShown;
            set
            {
                if (_isWindowShown == value || _windowManager == null)
                    return;
                _isWindowShown = value;
                if (value)
                {
                    _windowManager.OnLoad();
                    _windowManager.OnPluginEnable();
                    _windowManager.MainWindow.isShowWnd = true;
                }
                else
                {
                    _windowManager.OnPluginDisable();
                }
            }
        }

        private void Awake()
        {
            Log = Logger;
            Instance = this;
            MTEUtils.logOutput = WriteMteLog;
            _config = new PluginConfigStore(Path.Combine(Paths.ConfigPath, MyPluginInfo.PLUGIN_GUID + ".xml"), Log.LogWarning);
            _toggleKey = ToggleKeyRule.Resolve(_config.Config.toggleWindow, Log.LogWarning);
            GameHotkeyGuard.Install(() => _toggleKey, () => _isWindowShown && _windowManager.IsTyping);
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
            try
            {
                var manager = new WindowManager(Placements, Library, Presets, _config);
                manager.Init();
                _windowManager = manager;
            }
            catch (Exception e)
            {
                Log.LogError($"ウィンドウを初期化できなかったため、ウィンドウなしで動かします: {e}");
            }
        }

        private void Update()
        {
            Library?.Update();
            RuntimeChecks.Tick();
            try
            {
                if (_toggleKey.GetKeyDown())
                    IsWindowShown = !IsWindowShown;
                else if (IsWindowShown && !_windowManager.MainWindow.isShowWnd)
                    IsWindowShown = false;
                if (IsWindowShown)
                    _windowManager.Update();
            }
            catch (Exception e)
            {
                CloseWindowOnError(e);
            }
        }

        private void OnGUI()
        {
            if (!IsWindowShown)
                return;
            try
            {
                _windowManager.OnGUI();
            }
            catch (Exception e)
            {
                CloseWindowOnError(e);
            }
        }

        private void LateUpdate()
        {
            Placements?.LateUpdate();
            if (!IsWindowShown)
                return;
            try
            {
                _windowManager.LateUpdate();
            }
            catch (Exception e)
            {
                CloseWindowOnError(e);
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameHotkeyGuard.Uninstall();
            try
            {
                IsWindowShown = false;
                _windowManager?.Dispose();
            }
            catch (Exception e)
            {
                Log.LogError($"終了時にウィンドウを閉じられませんでした: {e}");
            }
            Placements?.Dispose();
            Placements = null;
            Library?.Dispose();
            Library = null;
        }

        /// <summary>ウィンドウの開閉キーを変えて設定に書く。読めないキーなら変えずに理由を返す</summary>
        internal string SetToggleKey(string text)
        {
            string error = null;
            var bind = ToggleKeyRule.Resolve(text, message => error = $"キーを読めません: {text}");
            if (error != null)
                return error;
            _toggleKey = bind;
            _config.Config.toggleWindow = bind.ToString();
            _config.Save();
            return null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                Placements?.Clear();
            try
            {
                if (scene.name == "SceneTitle")
                    IsWindowShown = false;
                _windowManager?.OnChangedSceneLevel(scene, mode);
            }
            catch (Exception e)
            {
                CloseWindowOnError(e);
            }
        }

        private void CloseWindowOnError(Exception error)
        {
            Log.LogError($"ウィンドウの処理で例外が出たため、ウィンドウを閉じます: {error}");
            _isWindowShown = false;
            try
            {
                _windowManager?.OnPluginDisable();
            }
            catch (Exception e)
            {
                Log.LogError($"ウィンドウを閉じる処理で例外が出ました: {e}");
            }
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
