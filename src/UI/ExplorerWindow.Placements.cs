using System.Collections.Generic;
using System.IO;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed partial class ExplorerWindow
    {
        private const float ListHeight = 132f;
        private const float ListRowHeight = 22f;
        private const float FieldLabelWidth = 50f;

        private sealed class AttachPoint
        {
            public string label;
            public string bone;
        }

        /// <summary>アタッチ先に選べるボーン。CRC のメイドで名前から引けることを実機で確かめた</summary>
        private static readonly List<AttachPoint> AttachPoints = new List<AttachPoint>
        {
            new AttachPoint { label = "原点", bone = "Bip01" },
            new AttachPoint { label = "頭", bone = "Bip01 Head" },
            new AttachPoint { label = "首", bone = "Bip01 Neck" },
            new AttachPoint { label = "胸", bone = "Bip01 Spine1a" },
            new AttachPoint { label = "右胸", bone = "Mune_R" },
            new AttachPoint { label = "左胸", bone = "Mune_L" },
            new AttachPoint { label = "骨盤", bone = "Bip01 Pelvis" },
            new AttachPoint { label = "左肩", bone = "Bip01 L UpperArm" },
            new AttachPoint { label = "右肩", bone = "Bip01 R UpperArm" },
            new AttachPoint { label = "左肘", bone = "Bip01 L Forearm" },
            new AttachPoint { label = "右肘", bone = "Bip01 R Forearm" },
            new AttachPoint { label = "左手", bone = "Bip01 L Hand" },
            new AttachPoint { label = "右手", bone = "Bip01 R Hand" },
            new AttachPoint { label = "左腿", bone = "Bip01 L Thigh" },
            new AttachPoint { label = "右腿", bone = "Bip01 R Thigh" },
            new AttachPoint { label = "左膝", bone = "Bip01 L Calf" },
            new AttachPoint { label = "右膝", bone = "Bip01 R Calf" },
            new AttachPoint { label = "左足", bone = "Bip01 L Foot" },
            new AttachPoint { label = "右足", bone = "Bip01 R Foot" },
        };

        private static readonly (GizmoTool tool, string label)[] GizmoTools =
        {
            (GizmoTool.Move, "移動"),
            (GizmoTool.Rotate, "回転"),
            (GizmoTool.Scale, "拡縮"),
        };

        private readonly GUIView _placementPanel = new GUIView();
        private readonly EditSession _edit = new EditSession();
        private readonly EulerDisplay _euler = new EulerDisplay();
        private readonly GUIComboBox<Maid> _characterCombo = new GUIComboBox<Maid>();
        private readonly GUIComboBox<AttachPoint> _boneCombo = new GUIComboBox<AttachPoint>();

        private void InitPlacements()
        {
            _characterCombo.getName = (maid, index) => maid != null && maid.status != null ? CharacterName(maid) : "";
            _characterCombo.labelWidth = FieldLabelWidth;
            _characterCombo.buttonSize = new Vector2(160f, RowHeight);
            _characterCombo.contentSize = new Vector2(200f, 300f);
            _boneCombo.items = AttachPoints;
            _boneCombo.currentIndex = 1;
            _boneCombo.getName = (point, index) => point.label;
            _boneCombo.labelWidth = FieldLabelWidth;
            _boneCombo.buttonSize = new Vector2(80f, RowHeight);
            _boneCombo.contentSize = new Vector2(100f, 300f);
        }

        /// <summary>
        /// 数値の欄で変えた値を置く。gesture と keyboardControl が同じ入力の続きなら、開いている履歴に足す。
        /// Click は 1 回で履歴 1 件になる
        /// </summary>
        internal void EditPose(int id, Vector3 position, Quaternion rotation, Vector3 scale, EditGesture gesture, int keyboardControl)
        {
            if (!_edit.Continues(id, gesture, keyboardControl))
            {
                CommitEdit();
                if (_edit.Open(id, gesture, keyboardControl))
                    _placements.BeginChange("数値の入力");
            }
            _placements.SetPose(id, position, rotation, scale);
        }

        /// <summary>開いている数値の入力を履歴 1 件として確定する</summary>
        internal void CommitEdit()
        {
            if (!_edit.IsOpen)
                return;
            _edit.Close();
            _placements.CommitChange();
        }

        private void EditPose(PlacedModel placed, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            EditPose(placed.Id, position, rotation, scale, CurrentGesture(), GUIUtility.keyboardControl);
        }

        private static EditGesture CurrentGesture()
        {
            var e = Event.current;
            if (e == null)
                return EditGesture.Click;
            switch (e.type)
            {
                case EventType.MouseDrag:
                    return EditGesture.Drag;
                case EventType.MouseDown:
                case EventType.MouseUp:
                    return EditGesture.Click;
                default:
                    return EditGesture.Typing;
            }
        }

        private void DrawPlacements(GUIView view, bool enabled)
        {
            var count = _placements.Placements.Count;
            view.BeginHorizontal();
            if (view.DrawButton("元に戻す", 80, RowHeight, enabled && (_placements.CanUndo || _edit.IsOpen)))
            {
                CommitEdit();
                _placements.Undo();
            }
            if (view.DrawButton("やり直す", 80, RowHeight, enabled && _placements.CanRedo))
                _placements.Redo();
            if (view.DrawButton("すべて削除", 90, RowHeight, enabled && count > 0))
            {
                CommitEdit();
                _placements.DeleteAll();
            }
            view.AddRightAlignSpace(GizmoTools.Length * (50f + view.margin) + 60f, RowHeight);
            foreach (var (tool, label) in GizmoTools)
            {
                if (view.DrawButton(label, 50, RowHeight, enabled, _gizmo.Tool == tool ? GUIView.option.accentColor : (Color?)null,
                    tooltip: "ギズモの操作。配置を選んでいる間は Z・X・C キーでも切り替える"))
                    _gizmo.Tool = tool;
            }
            var local = _gizmo.Space == GizmoSpace.Local;
            if (view.DrawButton(local ? "ローカル" : "ワールド", 60, RowHeight, enabled, tooltip: "ギズモの軸を配置の向きに合わせるか、ワールドの軸にするか"))
                _gizmo.Space = local ? GizmoSpace.Global : GizmoSpace.Local;
            view.EndLayout();

            var listRect = TakeRect(view, ListHeight);
            InitPanel(_placementPanel, view, listRect, enabled);
            DrawPlacementList(_placementPanel);

            view.DrawHorizontalLine(Color.gray);
            view.BeginScrollView();
            DrawSelected(view, enabled);
            view.EndScrollView();
        }

        private void DrawPlacementList(GUIView panel)
        {
            var placements = _placements.Placements;
            var width = panel.viewRect.width;
            var height = panel.viewRect.height;
            var contentWidth = Mathf.Max(width - ScrollBarWidth, 0f);
            panel.BeginScrollView(width, height, new Rect(0f, 0f, contentWidth, placements.Count * ListRowHeight), false, true);
            if (placements.Count == 0)
                GUI.Label(new Rect(4f, 0f, contentWidth, RowHeight), "配置はありません。アイテムのタブで置けます", GUIView.gsLabel);
            for (var i = 0; i < placements.Count; i++)
            {
                var placed = placements[i];
                var y = i * ListRowHeight;
                var visible = GUI.Toggle(new Rect(2f, y, 20f, RowHeight), placed.Visible, GUIContent.none, GUIView.gsToggle);
                if (visible != placed.Visible)
                {
                    CommitEdit();
                    _placements.SetVisible(placed.Id, visible);
                }
                var selected = placed.Id == _placements.SelectedId;
                GUI.color = selected ? GUIView.option.accentColor : Color.white;
                var clicked = GUI.Button(new Rect(24f, y, contentWidth - 50f, RowHeight), PlacementLabel(placed), GUIView.gsButton);
                GUI.color = Color.white;
                if (clicked)
                {
                    CommitEdit();
                    _placements.Select(selected ? 0 : placed.Id);
                }
                if (GUI.Button(new Rect(contentWidth - 22f, y, 22f, RowHeight), "×", GUIView.gsButton))
                {
                    CommitEdit();
                    _placements.Delete(placed.Id);
                    break;
                }
            }
            panel.currentPos.y = placements.Count * ListRowHeight;
            panel.EndScrollView(0f);
        }

        private static string PlacementLabel(PlacedModel placed)
        {
            var name = string.IsNullOrEmpty(placed.DisplayName) ? Path.GetFileNameWithoutExtension(placed.MenuPath) : placed.DisplayName;
            if (placed.LoadError != null)
                return $"{name} (読み込めません)";
            return placed.AttachTargetMissing ? $"{name} (アタッチ先なし)" : name;
        }

        private void DrawSelected(GUIView view, bool enabled)
        {
            var placed = _placements.Find(_placements.SelectedId);
            if (placed == null)
            {
                view.DrawLabel("配置を選んでください (一覧の名前か、シーンのギズモを押す)", -1, RowHeight);
                return;
            }
            view.DrawLabel(PlacementLabel(placed), -1, RowHeight);
            view.DrawLabel(placed.MenuPath, -1, RowHeight, SubColor);
            if (placed.LoadError != null)
                view.DrawLabel($"読み込めません: {placed.LoadError}", -1, RowHeight, ErrorColor);
            var attached = placed.Attach != null;
            view.DrawLabel(attached ? "位置と回転はアタッチ先のボーンからの値、拡縮はワールドの値" : "位置と回転と拡縮はワールドの値", -1, RowHeight, SubColor);

            view.DrawVector3Row(new GUIView.Vector3RowOption
            {
                label = "位置",
                labelWidth = FieldLabelWidth,
                dragSensitivity = 0.01f,
                fieldType = FloatFieldType.F3,
                value = placed.Position,
                onChanged = value => EditPose(placed, value, placed.Rotation, placed.Scale),
                onReset = () => EditPose(placed, attached ? Vector3.zero : SpawnPoint.Default(), placed.Rotation, placed.Scale),
                tooltip = attached ? "R でボーンの位置へ戻す" : "R でカメラの注視点へ戻す",
            });

            var id = placed.Id;
            var rotation = placed.Rotation;
            if (!_euler.TryGet(id, rotation, out var euler))
            {
                euler = rotation.eulerAngles;
                _euler.Remember(id, rotation, euler);
            }
            view.DrawVector3Row(new GUIView.Vector3RowOption
            {
                label = "回転",
                labelWidth = FieldLabelWidth,
                dragSensitivity = 1f,
                fieldType = FloatFieldType.F3,
                value = euler,
                onChanged = value =>
                {
                    var q = Quaternion.Euler(value);
                    _euler.Remember(id, q, value);
                    EditPose(placed, placed.Position, q, placed.Scale);
                },
                onReset = () =>
                {
                    _euler.Remember(id, Quaternion.identity, Vector3.zero);
                    EditPose(placed, placed.Position, Quaternion.identity, placed.Scale);
                },
            });

            view.DrawVector3Row(new GUIView.Vector3RowOption
            {
                label = "拡縮",
                labelWidth = FieldLabelWidth,
                dragSensitivity = 0.01f,
                fieldType = FloatFieldType.F3,
                value = placed.Scale,
                onChanged = value => EditPose(placed, placed.Position, placed.Rotation, value),
                onReset = () => EditPose(placed, placed.Position, placed.Rotation, Vector3.one),
            });

            view.DrawHorizontalLine(Color.gray);
            DrawAttach(view, placed, enabled);

            view.DrawHorizontalLine(Color.gray);
            if (view.DrawButton("読み直す", 90, RowHeight, enabled, tooltip: "この配置の .menu とテクスチャをファイルから読み直す"))
            {
                CommitEdit();
                if (_placements.Reload(id, out var error))
                    ShowMessage($"読み直しました: {PlacementLabel(placed)}");
                else
                    ShowError($"読み直せませんでした: {error}");
            }
        }

        private void DrawAttach(GUIView view, PlacedModel placed, bool enabled)
        {
            var attach = placed.Attach;
            view.DrawLabel(attach == null
                ? "アタッチ: なし (ワールドに置いています)"
                : $"アタッチ: {CharacterName(attach.CharacterGuid)} の {BoneLabel(attach.BoneName)}", -1, RowHeight);
            if (placed.AttachTargetMissing)
                view.DrawLabel("アタッチ先が見つかりません。最後に見たボーンの位置で止めています", -1, RowHeight, NoticeColor);

            SyncCharacters();
            _characterCombo.DrawButton("キャラ", view);
            _boneCombo.DrawButton("ボーン", view);
            view.BeginHorizontal();
            var character = _characterCombo.currentItem;
            if (view.DrawButton("アタッチ", 80, RowHeight, enabled && character != null,
                tooltip: "今の見た目の位置を保ったまま、選んだキャラのボーンに付いて動くようにする"))
            {
                CommitEdit();
                if (!_placements.Attach(placed.Id, new AttachTarget(character.status.guid, _boneCombo.currentItem.bone), out var error))
                    ShowError(error);
            }
            if (view.DrawButton("外す", 80, RowHeight, enabled && attach != null, tooltip: "今の見た目の位置のまま、ワールドに置き直す"))
            {
                CommitEdit();
                _placements.Attach(placed.Id, null, out _);
            }
            view.EndLayout();
        }

        /// <summary>アタッチ先の候補。シーンに出ていてボーンのあるキャラ</summary>
        private void SyncCharacters()
        {
            var current = _characterCombo.currentItem;
            var items = _characterCombo.items;
            items.Clear();
            var manager = GameMain.CharacterManager;
            if (manager != null && manager.allCharaList != null)
            {
                foreach (var chara in manager.allCharaList)
                {
                    if (chara != null && chara.status != null && chara.gameObject.activeInHierarchy && chara.body0 != null && chara.body0.m_trBones != null)
                        items.Add(chara);
                }
            }
            var index = current != null ? items.IndexOf(current) : -1;
            _characterCombo.currentIndex = index >= 0 ? index : 0;
        }

        private static string CharacterName(Maid maid)
        {
            var status = maid.status;
            if (!string.IsNullOrEmpty(status.lastName) && !string.IsNullOrEmpty(status.firstName) && status.lastName != status.firstName)
                return status.lastName + " " + status.firstName;
            if (!string.IsNullOrEmpty(status.lastName))
                return status.lastName;
            if (!string.IsNullOrEmpty(status.firstName))
                return status.firstName;
            return "(名前なし) " + ShortGuid(status.guid);
        }

        private static string CharacterName(string guid)
        {
            var manager = GameMain.CharacterManager;
            if (manager != null && manager.allCharaList != null)
            {
                foreach (var chara in manager.allCharaList)
                {
                    if (chara != null && chara.status != null && chara.status.guid == guid)
                        return CharacterName(chara);
                }
            }
            return "(いないキャラ) " + ShortGuid(guid);
        }

        private static string ShortGuid(string guid) => string.IsNullOrEmpty(guid) || guid.Length <= 8 ? guid : guid.Substring(0, 8);

        private static string BoneLabel(string bone)
        {
            foreach (var point in AttachPoints)
            {
                if (point.bone == bone)
                    return point.label;
            }
            return bone;
        }
    }
}
