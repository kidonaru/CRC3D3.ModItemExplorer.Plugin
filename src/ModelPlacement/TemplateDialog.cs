using System;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed class TemplateDialog
    {
        private const int WindowId = 582881;
        private const string FieldName = "ModItemExplorer.TemplateName";
        private const int Width = 400;
        private const int Height = 154;

        public readonly StudioModelStatWrapper root;
        private readonly Action _close;
        private string _name = "";
        private string _error;
        private bool _focus = true;

        public TemplateDialog(StudioModelStatWrapper root, Action close)
        {
            this.root = root;
            _close = close;
        }

        public void Draw()
        {
            GUIScale.ModalWindow(WindowId, GUIScale.CenterOnScreen(Width, Height),
                DrawContent, "テンプレートに登録", GUIView.gsWin);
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

            GUI.Label(new Rect(16, 26, 368, 20), "親モデル　" + manager.GetModelDisplayName(root), GUIView.gsLabel);
            GUI.Label(new Rect(16, 54, 96, 24), "テンプレート名", GUIView.gsLabel);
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
            submit = (GUI.Button(new Rect(290, 114, 94, 26), "登録", GUIView.gsButton) || submit) && GUI.enabled;
            GUI.enabled = enabled;
            if (cancel || (submit && manager.TryRegisterTemplate(_name.Trim(), root, out _error)))
            {
                GUI.FocusControl(null);
                _close();
            }
        }
    }
}
