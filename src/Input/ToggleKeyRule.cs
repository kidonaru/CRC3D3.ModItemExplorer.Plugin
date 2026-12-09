using System;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class ToggleKeyRule
    {
        public const string DefaultKey = "Alt+I";

        public static bool IsUsable(KeyCode keyCode)
        {
            switch (keyCode)
            {
                case KeyCode.None:
                case KeyCode.LeftAlt:
                case KeyCode.RightAlt:
                case KeyCode.AltGr:
                case KeyCode.LeftControl:
                case KeyCode.RightControl:
                case KeyCode.LeftShift:
                case KeyCode.RightShift:
                case KeyCode.LeftCommand:
                case KeyCode.RightCommand:
                case KeyCode.LeftWindows:
                case KeyCode.RightWindows:
                    return false;
                default:
                    return Enum.IsDefined(typeof(KeyCode), keyCode);
            }
        }

        public static KeyBind Resolve(string text, Action<string> warn)
        {
            var bind = new KeyBind(text ?? "");
            if (IsUsable(bind.keyCode) && CountMainKeys(text) == 1)
                return bind;

            warn($"ウィンドウを開閉するキーの設定を読めないため、{DefaultKey} を使います: {text}");
            return new KeyBind(DefaultKey);
        }

        /// <summary>修飾キー（Ctrl・Shift・Alt）以外の項目の数。KeyBind は押すキーが複数あると最後の 1 つだけを残すため、その前に数える</summary>
        private static int CountMainKeys(string text)
        {
            var count = 0;
            foreach (var part in text.Split('+'))
            {
                if (part != "Ctrl" && part != "Shift" && part != "Alt")
                    count++;
            }
            return count;
        }
    }
}
