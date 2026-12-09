using System.Collections.Generic;
using System.Linq;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed partial class ExplorerWindow
    {
        private const float PresetButtonWidth = 60f;

        private IReadOnlyList<string> _presetNames = new string[0];
        private string _presetName = "";
        /// <summary>削除をもう 1 度押すのを待っているプリセット</summary>
        private string _confirmDelete;

        internal void RefreshPresetNames() => _presetNames = _presets.Names();

        /// <summary>今の配置を name で保存する。失敗したら理由を返す</summary>
        internal string SavePreset(string name)
        {
            CommitEdit();
            var error = _presets.Save(name, _placements.CaptureStates());
            RefreshPresetNames();
            if (error != null)
                ShowError(error);
            else
                ShowMessage($"プリセット「{name.Trim()}」に {_placements.Placements.Count} 体を保存しました");
            return error;
        }

        /// <summary>今の配置をすべて name のプリセットに置き換える。履歴 1 件になる。失敗したら理由を返す</summary>
        internal string LoadPreset(string name)
        {
            CommitEdit();
            var states = _presets.Load(name, out var error);
            if (states == null)
            {
                ShowError(error);
                return error;
            }
            _placements.ReplaceAll(states, "プリセットの読込");
            var failed = _placements.Placements.Count(p => p.LoadError != null);
            if (failed > 0)
                ShowError($"プリセット「{name}」を読みました。{failed} 体は読み込めず、場所だけを持っています");
            else
                ShowMessage($"プリセット「{name}」を読みました ({states.Length} 体)");
            return null;
        }

        private void DrawPresets(GUIView view, bool enabled)
        {
            var trimmed = _presetName.Trim();
            var exists = _presetNames.Contains(trimmed);
            view.BeginHorizontal();
            view.DrawLabel("名前", 36, RowHeight);
            var fieldWidth = view.viewRect.width - view.padding.x * 2 - view.currentPos.x - 90f - view.margin;
            view.DrawTextField(_presetName, fieldWidth, RowHeight, text => _presetName = text);
            if (view.DrawButton(exists ? "上書き保存" : "保存", 90, RowHeight, enabled && trimmed.Length > 0))
                SavePreset(trimmed);
            view.EndLayout();
            view.DrawLabel($"今の配置 {_placements.Placements.Count} 体を保存します。読込は今の配置をすべて置き換えます (元に戻せます)", -1, RowHeight, SubColor);
            view.DrawHorizontalLine(Color.gray);

            view.BeginScrollView();
            if (_presetNames.Count == 0)
                view.DrawLabel("プリセットはありません", -1, RowHeight);
            foreach (var name in _presetNames)
            {
                view.BeginHorizontal();
                var nameWidth = view.viewRect.width - view.padding.x * 2 - (PresetButtonWidth + view.margin) * 2 - view.margin;
                view.DrawLabel(name, nameWidth, RowHeight, name == trimmed ? GUIView.option.accentColor : (Color?)null,
                    onClickAction: () => _presetName = name);
                if (view.DrawButton("読込", PresetButtonWidth, RowHeight, enabled))
                    LoadPreset(name);
                var confirming = _confirmDelete == name;
                if (view.DrawButton(confirming ? "本当に?" : "削除", PresetButtonWidth, RowHeight, enabled, confirming ? ErrorColor : (Color?)null))
                {
                    if (confirming)
                        DeletePreset(name);
                    else
                        _confirmDelete = name;
                }
                view.EndLayout();
            }
            view.EndScrollView();
        }

        private void DeletePreset(string name)
        {
            _confirmDelete = null;
            var error = _presets.Delete(name);
            RefreshPresetNames();
            if (error != null)
                ShowError(error);
            else
                ShowMessage($"プリセット「{name}」を削除しました");
        }
    }
}
