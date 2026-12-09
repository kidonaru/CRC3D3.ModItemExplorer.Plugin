using System;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// プラグインのキー設定と同じ組み合わせが押されている間、同じキーに割り当てられたゲームの操作を止めるための判断
    /// </summary>
    public static class HotkeyInputRule
    {
        [Flags]
        public enum Modifiers
        {
            None = 0,
            Ctrl = 1,
            Shift = 2,
            Alt = 4,
        }

        public static Modifiers ToModifiers(bool ctrl, bool shift, bool alt)
        {
            return (ctrl ? Modifiers.Ctrl : Modifiers.None) |
                (shift ? Modifiers.Shift : Modifiers.None) |
                (alt ? Modifiers.Alt : Modifiers.None);
        }

        /// <summary>
        /// gameKey が、bindKey と bindModifiers のキー設定に取られているかを返す。pressed は今押されている修飾キー。
        /// </summary>
        public static bool IsReserved(KeyCode bindKey, Modifiers bindModifiers, KeyCode gameKey, Modifiers pressed)
        {
            return bindKey == gameKey && bindModifiers == pressed;
        }
    }
}
