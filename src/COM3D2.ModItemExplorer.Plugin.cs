using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using COM3D2.MotionTimelineEditor;
using System.Reflection;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class GUIOption : GUIOptionBase
    {
        public override float keyRepeatTimeFirst => config.keyRepeatTimeFirst;
        public override float keyRepeatTime => config.keyRepeatTime;
        public override bool useHSVColor
        {
            get => config.useHSVColor;
            set
            {
                config.useHSVColor = value;
                config.dirty = true;
            }
        }
        public override Color windowHoverColor => config.windowHoverColor;
        public override Color accentColor => Color.cyan;
        public override Texture2D changeIcon => null;
        public override Texture2D favoriteOffIcon => PluginInfo.FavoriteOffIconTexture;
        public override Texture2D favoriteOnIcon => PluginInfo.FavoriteOnIconTexture;

        private static Config config => ConfigManager.instance.config;
    }

    [BepInEx.BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public class ModItemExplorer : BepInEx.BaseUnityPlugin
    {
        private bool _isEnable = false;
        public bool isEnable
        {
            get => _isEnable;
            set
            {
                if (_isEnable == value)
                {
                    return;
                }

                _isEnable = value;

                if (value)
                {
                    OnPluginEnable();
                }
                else
                {
                    OnPluginDisable();
                }
            }
        }

        public static ModItemExplorer instance { get; private set; }

        private static ManagerRegistry managerRegistry => ManagerRegistry.instance;
        private static WindowManager windowManager => WindowManager.instance;
        private static ConfigManager configManager => ConfigManager.instance;
        private static Config config => ConfigManager.instance.config;
        private static ModItemManager modItemManager => ModItemManager.instance;

        public ModItemExplorer()
        {
        }

        public void Awake()
        {
            instance = this;
            MTEUtils.logOutput = WriteMteLog;
            MTEUtils.coroutineHost = this;
            GameHotkeyGuard.Install(
                () => config.keyBinds[KeyBindType.PluginToggle],
                key => isEnable && (windowManager.isTyping
                    || (ModItemWindow.IsPlacementKey(key) && SelfModelPlacer.instance.hasPreview)
                    || (FreeCameraManager.instance.isActive && FreeCameraManager.IsMoveKey(key))));
        }

        public void Start()
        {
            try
            {
                Initialize();
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        public void Update()
        {
            try
            {
                if (!config.pluginEnabled)
                {
                    return;
                }

                modItemManager.PreUpdate();
                SelfModelPlacer.instance.ReleaseDestroyedModels();
                SelfModelPlacer.instance.ApplyPendingStartupPreset();

                if (config.GetKeyDown(KeyBindType.PluginToggle))
                {
                    isEnable = !isEnable;
                }

                if (isEnable)
                {
                    managerRegistry.Update();
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        public void LateUpdate()
        {
            try
            {
                if (!config.pluginEnabled)
                {
                    return;
                }

                if (isEnable)
                {
                    managerRegistry.LateUpdate();
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        public void OnChangedSceneLevel(Scene scene, LoadSceneMode sceneMode)
        {
            try
            {
                if (!config.pluginEnabled || sceneMode != LoadSceneMode.Single)
                {
                    return;
                }

                if (scene.name == "SceneTitle")
                {
                    this.isEnable = false;
                }

                managerRegistry.OnChangedSceneLevel(scene, sceneMode);
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        void OnApplicationQuit()
        {
            configManager.SaveConfigXml();
        }

        void OnDestroy()
        {
            modItemManager.CloseArchive();
            GameHotkeyGuard.Uninstall();
        }

        private void Initialize()
        {
            try
            {
                MTEUtils.Log("初期化中...");
                MTEUtils.LogDebug("Unity Version: " + Application.unityVersion);

                System.IO.Directory.CreateDirectory(PluginUtils.UserDataPath);
                configManager.Init();
                MainThreadDispatcher.Initialize();

                GUIView.option = new GUIOption();

                if (!config.pluginEnabled)
                {
                    MTEUtils.Log("プラグインが無効になっています");
                    return;
                }

                SceneManager.sceneLoaded += OnChangedSceneLevel;

                managerRegistry.RegisterManager(ItemHistoryManager.instance);
                managerRegistry.RegisterManager(ModItemManager.instance);
                managerRegistry.RegisterManager(TextureManager.instance);
                managerRegistry.RegisterManager(WindowManager.instance);
                managerRegistry.RegisterManager(FreeCameraManager.instance);
                managerRegistry.RegisterManager(ConfigManager.instance);
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        public void OnGUI()
        {
            try
            {
                if (isEnable)
                {
                    windowManager.OnGUI();
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        public void OnLoad()
        {
            MTEUtils.LogDebug("ModItemExplorer.OnLoad");
            managerRegistry.OnLoad();
        }

        private void OnPluginEnable()
        {
            MTEUtils.Log("プラグインが有効になりました");
            managerRegistry.OnPluginEnable();
            OnLoad();
        }

        private void OnPluginDisable()
        {
            MTEUtils.Log("プラグインが無効になりました");
            managerRegistry.OnPluginDisable();
        }

        private void WriteMteLog(MTEUtils.LogLevel level, string message, Exception e)
        {
            switch (level)
            {
                case MTEUtils.LogLevel.Exception:
                    Logger.LogError(e);
                    break;
                case MTEUtils.LogLevel.Error:
                    Logger.LogError(message);
                    break;
                case MTEUtils.LogLevel.Warning:
                    Logger.LogWarning(message);
                    break;
                default:
                    Logger.LogInfo(message);
                    break;
            }
        }
    }
}
