using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;

namespace COM3D2.MotionTimelineEditor
{
    public static partial class MTEUtils
    {
        private static string _pluginName = null;
        public static string PluginName
        {
            get
            {
                if (_pluginName == null)
                {
                    var name = typeof(MTEUtils).Assembly.GetName().Name;
                    _pluginName = name.Replace("CRC3D3.", "").Replace(".Plugin", "");
                }
                return _pluginName;
            }
        }

        public enum LogLevel
        {
            Info,
            Warning,
            Error,
            Exception,
        }

        /// <summary>
        /// ログの出力先。既定は何もしない。
        /// プラグイン本体が起動時に BepInEx のロガーへ差し替える。
        /// </summary>
        public static Action<LogLevel, string, Exception> logOutput = (level, message, e) => { };

        [Conditional("DEBUG")]
        public static void LogDebug(string format, params object[] args)
        {
            logOutput(LogLevel.Info, "[Debug] " + PluginName + ": " + string.Format(format, args), null);
        }

        public static void Log(string format, params object[] args)
        {
            logOutput(LogLevel.Info, PluginName + ": " + string.Format(format, args), null);
        }

        public static void LogWarning(string format, params object[] args)
        {
            logOutput(LogLevel.Warning, PluginName + ": " + string.Format(format, args), null);
        }

        public static void LogError(string format, params object[] args)
        {
            string message = PluginName + ": " + string.Format(format, args);
#if DEBUG
            message += "\n" + Environment.StackTrace;
#endif
            logOutput(LogLevel.Error, message, null);
        }

        public static void LogException(Exception e)
        {
            logOutput(LogLevel.Exception, e != null ? e.ToString() : "", e);
        }

        public static void OpenDirectory(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            path = Path.GetFullPath(path);
            LogDebug("ディレクトリを開きます: {0}", path);

            if (File.Exists(path))
            {
                Process.Start("explorer.exe", "/select," + path);
            }
            else if (Directory.Exists(path))
            {
                Process.Start("explorer.exe", path);
            }
            else
            {
                LogWarning("指定されたディレクトリが存在しません: {0}", path);
            }
        }

        public static string CombinePaths(params string[] parts)
        {
            return parts.Aggregate(Path.Combine);
        }

        /// <summary>
        /// スクリーン座標系のマウス位置の取得処理。
        /// Input.mousePosition が変換済み座標を返す環境（RT への描画等）では
        /// プラグイン側で生座標を返す関数に差し替える
        /// </summary>
        public static Func<Vector3> mousePositionGetter = () => Input.mousePosition;

        public static Vector3 mousePosition => mousePositionGetter();

        /// <summary>マウス位置を GUI 座標系 (左上原点) で返す</summary>
        public static Vector2 rawGuiPosition => new Vector2(mousePosition.x, Screen.height - mousePosition.y);

        /// <summary>
        /// 指定ウィンドウ以外の IMGUI ウィンドウがその座標を覆っているかの判定フック。
        /// 既定は常に false
        /// </summary>
        public static Func<int, Vector2, bool> isOverOtherWindowChecker = (windowId, guiPos) => false;

        /// <summary>
        /// マウスカーソルが GUI 座標系のウィンドウ矩形上にあるか（OnGUI 外からも呼べる）。
        /// 描画中の要素に対する判定は GUIView.IsMouseOverRect を使うこと
        /// </summary>
        public static bool IsMouseOverWindowRect(Rect windowRect)
        {
            var mousePosition = MTEUtils.mousePosition;
            var guiY = Screen.height - mousePosition.y;
            return mousePosition.x > windowRect.x &&
                mousePosition.x < windowRect.x + windowRect.width &&
                guiY > windowRect.y &&
                guiY < windowRect.y + windowRect.height;
        }

        public static void ResetInputOnScroll(Rect windowRect)
        {
            if (IsMouseOverWindowRect(windowRect) && Input.GetAxis("Mouse ScrollWheel") != 0f)
            {
                Input.ResetInputAxes();
            }
        }

        public static List<T> GetEnumValues<T>() where T : Enum
        {
            return Enum.GetValues(typeof(T)).Cast<T>().ToList();
        }

        /// <summary>ExecuteNextFrame のコルーチンを回す。プラグインが Awake で自分を入れる</summary>
        public static MonoBehaviour coroutineHost;

        public static void ExecuteNextFrame(Action action)
        {
            coroutineHost.StartCoroutine(ExecuteNextFrameInternal(action));
        }

        private static IEnumerator ExecuteNextFrameInternal(Action action)
        {
            yield return null;
            action?.Invoke();
        }

        public static void EnqueueAction(Action action)
        {
            MainThreadDispatcher.Enqueue(action);
        }

        public static void ShowDialog(string message)
        {
            DialogPopupWindow.ShowDialog(message);
        }

        public static void ShowConfirmDialog(string message, Action onYes, Action onNo = null)
        {
            DialogPopupWindow.ShowConfirmDialog(message, onYes, onNo);
        }

        /// <summary>表示中でボーンのあるキャラ。CRC ではメイドと男性が混ざる</summary>
        public static List<Maid> GetReadyMaidList()
        {
            var result = new List<Maid>();
            var characterManager = GameMain.CharacterManager;
            if (characterManager == null)
            {
                return result;
            }

            foreach (var maid in characterManager.allCharaList)
            {
                if (maid != null && maid.Visible && maid.body0 != null && maid.body0.m_trBones != null)
                {
                    result.Add(maid);
                }
            }
            return result;
        }

        /// <summary>status.guid が一致するキャラ。いなければ null</summary>
        public static Maid GetMaidByGuid(string guid)
        {
            var characterManager = GameMain.CharacterManager;
            if (characterManager == null || string.IsNullOrEmpty(guid))
            {
                return null;
            }

            foreach (var maid in characterManager.allCharaList)
            {
                if (maid != null && maid.status != null && maid.status.guid == guid)
                {
                    return maid;
                }
            }
            return null;
        }

        /// <summary>「姓 名」。片方だけか姓と名が同じならその 1 つ、どちらも無ければ guid の先頭 8 文字</summary>
        public static string GetMaidName(Maid maid)
        {
            var status = maid.status;
            if (!string.IsNullOrEmpty(status.lastName) && !string.IsNullOrEmpty(status.firstName) && status.lastName != status.firstName)
            {
                return status.lastName + " " + status.firstName;
            }
            if (!string.IsNullOrEmpty(status.lastName))
            {
                return status.lastName;
            }
            if (!string.IsNullOrEmpty(status.firstName))
            {
                return status.firstName;
            }
            return "(名前なし) " + (status.guid.Length <= 8 ? status.guid : status.guid.Substring(0, 8));
        }
    }
}
