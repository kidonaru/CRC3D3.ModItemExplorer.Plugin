using System;
using COM3D2.MotionTimelineEditor;
using CRC;
using HarmonyLib;
using Scourt.Utility;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// 次のキーをゲームの操作に届かせない。ウィンドウを開閉するキー (既定 Alt+I) が押されている間の同じキーは
    /// CRC.InputManager の GetKey / GetKeyDown / GetKeyUp で止める。ウィンドウの入力欄に打っている間のキーと、フリーカメラの間の移動のキーは、
    /// InputManager と移動 (WASD) の両方が通る InputUtility の GetKey / GetKeyDown / GetKeyUp で止める
    /// </summary>
    internal static class GameHotkeyGuard
    {
        private static readonly string[] PatchedMethods = { "GetKey", "GetKeyDown", "GetKeyUp" };

        private static Harmony _harmony;
        private static Func<KeyBind> _getToggleKey;
        private static Func<KeyCode, bool> _shouldBlockGameKey;
        private static bool _disabledAfterFailure;

        /// <summary>
        /// パッチを当てる。getToggleKey と shouldBlockGameKey は毎回呼ぶ。
        /// 2 回目以降は何もしない。パッチに失敗したら当てた分も外してエラーを出し、遮断なしで動く
        /// </summary>
        public static void Install(Func<KeyBind> getToggleKey, Func<KeyCode, bool> shouldBlockGameKey)
        {
            if (_harmony != null)
                return;

            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID + ".hotkeyguard");
            try
            {
                _getToggleKey = getToggleKey;
                _shouldBlockGameKey = shouldBlockGameKey;
                Patch(harmony, typeof(InputManager), typeof(VirtualKeyCode), nameof(ToggleKeyPrefix));
                Patch(harmony, typeof(InputUtility), typeof(KeyCode), nameof(BlockGameKeyPrefix));
                _harmony = harmony;
            }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                _getToggleKey = null;
                _shouldBlockGameKey = null;
                MTEUtils.LogError("キー入力の遮断を初期化できなかったため、遮断なしで動かします: {0}", e);
            }
        }

        public static void Uninstall()
        {
            if (_harmony == null)
                return;
            _harmony.UnpatchSelf();
            _harmony = null;
            _getToggleKey = null;
            _shouldBlockGameKey = null;
        }

        /// <summary>InputUtility の遮断を通ったゲームの呼び出しの数</summary>
        internal static long GameKeyChecks { get; private set; }

        private static void Patch(Harmony harmony, Type type, Type keyType, string prefixName)
        {
            var prefix = new HarmonyMethod(typeof(GameHotkeyGuard), prefixName);
            foreach (var name in PatchedMethods)
            {
                var method = AccessTools.Method(type, name, new[] { keyType });
                if (method == null)
                {
                    MTEUtils.LogWarning("キー入力の遮断: {0}.{1} が見つかりません。ウィンドウで押したキーがゲームにも届くことがあります", type.Name, name);
                    continue;
                }
                harmony.Patch(method, prefix: prefix);
            }
        }

        /// <returns>ゲームの元のメソッドを呼ぶなら true</returns>
        private static bool ToggleKeyPrefix(VirtualKeyCode virtualKeyCode, ref bool __result)
        {
            try
            {
                if (_disabledAfterFailure || !IsReserved(virtualKeyCode))
                    return true;
            }
            catch (Exception e)
            {
                return DisableAfterFailure(e);
            }
            __result = false;
            return false;
        }

        /// <returns>ゲームの元のメソッドを呼ぶなら true</returns>
        private static bool BlockGameKeyPrefix(KeyCode key, ref bool __result)
        {
            GameKeyChecks++;
            try
            {
                if (_disabledAfterFailure || key >= KeyCode.Mouse0 || _shouldBlockGameKey == null || !_shouldBlockGameKey(key))
                    return true;
            }
            catch (Exception e)
            {
                return DisableAfterFailure(e);
            }
            __result = false;
            return false;
        }

        private static bool DisableAfterFailure(Exception e)
        {
            if (!_disabledAfterFailure)
            {
                _disabledAfterFailure = true;
                MTEUtils.LogError("キー入力の遮断: 判定に失敗しました。以後はゲームへ素通しします。{0}", e);
            }
            return true;
        }

        private static bool IsReserved(VirtualKeyCode virtualKeyCode)
        {
            var bind = _getToggleKey?.Invoke();
            if (bind == null || !InputManager.KeyCodeTable.TryGetValue(virtualKeyCode, out var gameKey) || gameKey != bind.keyCode)
                return false;

            var pressed = HotkeyInputRule.ToModifiers(
                Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl),
                Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
            var bindModifiers = HotkeyInputRule.ToModifiers(bind.ctrl, bind.shift, bind.alt);
            return HotkeyInputRule.IsReserved(bind.keyCode, bindModifiers, gameKey, pressed);
        }
    }
}
