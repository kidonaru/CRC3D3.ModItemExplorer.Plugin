using System;
using System.IO;
using BepInEx;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed partial class ExplorerWindow
    {
        private static readonly (GizmoVisibility value, string label)[] GizmoVisibilities =
        {
            (GizmoVisibility.Hidden, "出さない"),
            (GizmoVisibility.Selected, "選択中だけ"),
            (GizmoVisibility.All, "すべて"),
        };

        private string _newRoot = "";
        private string _toggleKeyText;

        /// <summary>Mod フォルダーを足して一覧を読み直す。失敗したら理由を返す</summary>
        internal string AddModRoot(string path)
        {
            path = (path ?? "").Trim().Trim('"');
            string error = null;
            if (path.Length == 0 || !Path.IsPathRooted(path))
                error = $"フォルダーをフルパスで入れてください: {path}";
            else if (!Directory.Exists(path))
                error = $"フォルダーがありません: {path}";
            else if (_config.Config.extraModRoots.Exists(root => string.Equals(root.Trim(), path, StringComparison.OrdinalIgnoreCase)))
                error = $"もう足してあります: {path}";
            if (error != null)
            {
                ShowError(error);
                return error;
            }
            _config.Config.extraModRoots.Add(path);
            _config.Save();
            _library.Reload();
            ShowMessage($"Mod フォルダーを足しました。一覧を読み直しています: {path}");
            return null;
        }

        internal void RemoveModRoot(string path)
        {
            _config.Config.extraModRoots.Remove(path);
            _config.Save();
            _library.Reload();
            ShowMessage($"Mod フォルダーを外しました。一覧を読み直しています: {path}");
        }

        private void DrawSettings(GUIView view, bool enabled)
        {
            var config = _config.Config;
            view.BeginScrollView();

            view.DrawLabel("Mod フォルダー", -1, RowHeight, GUIView.option.accentColor);
            view.DrawLabel($"{Path.Combine(Paths.GameRootPath, "Mod")} (いつも読む)", -1, RowHeight);
            foreach (var root in config.extraModRoots.ToArray())
            {
                view.BeginHorizontal();
                view.DrawLabel(root, view.viewRect.width - view.padding.x * 2 - 60f - view.margin, RowHeight);
                if (view.DrawButton("外す", 60, RowHeight, enabled))
                    RemoveModRoot(root);
                view.EndLayout();
            }
            view.BeginHorizontal();
            view.DrawTextField(_newRoot, view.viewRect.width - view.padding.x * 2 - 60f - view.margin, RowHeight, text => _newRoot = text);
            if (view.DrawButton("足す", 60, RowHeight, enabled && _newRoot.Trim().Length > 0) && AddModRoot(_newRoot) == null)
                _newRoot = "";
            view.EndLayout();
            view.DrawLabel("フォルダーを足すか外すと、Mod の一覧を読み直します", -1, RowHeight, SubColor);
            view.AddSpace(6);

            view.DrawLabel("ウィンドウの開閉キー", -1, RowHeight, GUIView.option.accentColor);
            if (_toggleKeyText == null)
                _toggleKeyText = config.toggleWindow;
            view.BeginHorizontal();
            view.DrawTextField(_toggleKeyText, 160, RowHeight, text => _toggleKeyText = text);
            if (view.DrawButton("変える", 60, RowHeight, enabled && _toggleKeyText != config.toggleWindow))
            {
                var error = Plugin.Instance.SetToggleKey(_toggleKeyText);
                if (error != null)
                    ShowError(error);
                else
                    ShowMessage($"ウィンドウの開閉キーを {config.toggleWindow} にしました");
                _toggleKeyText = config.toggleWindow;
            }
            view.DrawLabel("例: Alt+I、Ctrl+Shift+F5", -1, RowHeight, SubColor);
            view.EndLayout();
            view.AddSpace(6);

            view.DrawLabel("ギズモ", -1, RowHeight, GUIView.option.accentColor);
            view.BeginHorizontal();
            view.DrawLabel("出す配置", 70, RowHeight);
            foreach (var (value, label) in GizmoVisibilities)
            {
                if (view.DrawButton(label, 80, RowHeight, enabled, config.gizmoVisibility == value ? GUIView.option.accentColor : (Color?)null))
                {
                    config.gizmoVisibility = value;
                    _gizmo.Visibility = value;
                    _config.Save();
                }
            }
            view.EndLayout();
            view.DrawLabel($"切り替えキー: 移動 {config.gizmoMoveKey}、回転 {config.gizmoRotateKey}、拡縮 {config.gizmoScaleKey} (設定ファイルで変えられます)",
                -1, RowHeight, SubColor);

            view.EndScrollView();
        }
    }
}
