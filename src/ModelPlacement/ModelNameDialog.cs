using System;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed class ModelNameDialog
    {
        public enum Purpose { Template, CreateDirectory, RenameDirectory }

        private const int WindowId = 582881;
        private const string FieldName = "ModItemExplorer.TemplateName";
        private const int Width = 400;
        private const int Height = 154;

        public readonly StudioModelStatWrapper root;
        private readonly Purpose _purpose;
        private readonly string _title;
        private readonly Action _close;
        private string _name = "";
        private string _error;
        private bool _focus = true;

        public ModelNameDialog(Purpose purpose, StudioModelStatWrapper root, Action close)
        {
            _purpose = purpose;
            this.root = root;
            _close = close;
            _title = purpose switch
            {
                Purpose.Template => "テンプレートに登録",
                Purpose.CreateDirectory => "ディレクトリを追加",
                _ => "ディレクトリ名を変更",
            };
            if (purpose == Purpose.RenameDirectory) _name = root.displayName;
        }

        public void Draw()
        {
            GUIScale.ModalWindow(WindowId, GUIScale.CenterOnScreen(Width, Height),
                DrawContent, _title, GUIView.gsWin);
            GUI.BringWindowToFront(WindowId);
        }

        private void DrawContent(int id)
        {
            var manager = ModItemManager.instance;
            var ev = Event.current;
            var keyDown = ev.type == EventType.KeyDown && string.IsNullOrEmpty(Input.compositionString);
            var submit = keyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter);
            var cancel = keyDown && ev.keyCode == KeyCode.Escape;
            if (submit || cancel) ev.Use();

            var label = _purpose == Purpose.RenameDirectory ? "変更対象" : "親モデル";
            GUI.Label(new Rect(16, 26, 368, 20), label + "　" + (manager.GetModelDisplayName(root) ?? "最上位"), GUIView.gsLabel);
            GUI.Label(new Rect(16, 54, 96, 24), _purpose == Purpose.Template ? "テンプレート名" : "名前", GUIView.gsLabel);
            GUI.SetNextControlName(FieldName);
            var name = GUI.TextField(new Rect(116, 54, 268, 24), _name, GUIView.gsTextField);
            if (_focus && ev.type == EventType.Repaint)
            {
                GUI.FocusControl(FieldName);
                _focus = false;
            }
            if (_name != name)
            {
                _name = name;
                _error = null;
            }
            if (_error != null)
            {
                GUI.Label(new Rect(16, 82, 368, 24), _error, GUIView.gsLabel);
            }

            cancel |= GUI.Button(new Rect(186, 114, 94, 26), "キャンセル", GUIView.gsButton);
            var enabled = GUI.enabled;
            GUI.enabled = enabled && !manager.isLoading && !string.IsNullOrWhiteSpace(_name);
            var action = _purpose == Purpose.Template ? "登録" : _purpose == Purpose.CreateDirectory ? "追加" : "変更";
            submit = (GUI.Button(new Rect(290, 114, 94, 26), action, GUIView.gsButton) || submit) && GUI.enabled;
            GUI.enabled = enabled;
            if (cancel || (submit && Submit(_name.Trim())))
            {
                GUI.FocusControl(null);
                _close();
            }
        }

        private bool Submit(string name)
        {
            if (_purpose == Purpose.Template)
                return ModItemManager.instance.TryRegisterTemplate(name, root, out _error);

            var placer = SelfModelPlacer.instance;
            if (_purpose == Purpose.RenameDirectory
                ? placer.RenameDirectory(root, name)
                : placer.CreateDirectory(name, root) != null)
                return true;
            _error = "ディレクトリを更新できませんでした。";
            return false;
        }
    }
}
