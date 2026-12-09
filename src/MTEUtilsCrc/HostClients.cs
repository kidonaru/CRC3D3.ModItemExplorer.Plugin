using System;
using UnityEngine;

namespace COM3D2.MotionTimelineEditor
{
    /// <summary>SceneEditor のドッキングへの連携口。常に独立ウィンドウとして振る舞わせる</summary>
    public static class DockingClient
    {
        public static bool isAvailable => false;

        /// <summary>登録できないので常に null を返す。以降のメソッドは null ハンドルを受けて何もしない</summary>
        public static object Register(
            int windowId, string title,
            Func<Rect> getRect, Action<Rect> setRect,
            Func<bool> isVisible, Action<bool> setTabVisible)
        {
            return null;
        }

        public static void Unregister(object handle) { }
        public static void NotifyHeaderMouseDown(object handle) { }
        public static void EnableConnect(object handle) { }
        public static void NotifyDragMouseDown(object handle) { }
        public static bool IsSnapDragging(object handle) => false;
        public static bool IsConnected(object handle) => false;
        public static Rect SnapResize(object handle, Rect rect, int edges) => rect;
        public static void EnableTabBar(object handle, Action<string[], int> onTabBarChanged) { }
        public static void EnableGuiScale(object handle, Func<float> getScale) { }
        public static void NotifyTabMouseDown(object handle, int tabIndex, float x, float y) { }
        public static void ActivateTab(object handle) { }
        public static float GetTabScrollX(object handle, float fallback) => fallback;
        public static void SetTabScrollX(object handle, float scrollX) { }
        public static void ActivateTabIndex(object handle, int tabIndex) { }
    }

    /// <summary>InputRemapper への連携口。mousePositionGetter を差し替えない</summary>
    public static class InputRemapperClient
    {
        public static void Update() { }
    }
}
