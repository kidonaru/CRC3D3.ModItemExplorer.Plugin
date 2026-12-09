using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static partial class RuntimeChecks
    {
        private const string UiPreset = "__ui_check";
        private const int UiTypingControl = 9001;

        private sealed class UiRun
        {
            public int lifecycleRounds, rounds, round, failureCount, maxIndicatorLead = int.MaxValue, minIndicatorLead = int.MaxValue;
            public long maxAddMs, totalAddMs;
            public int highlightedMaterials, pulsedMaterials;
            public string phase = "start", totalsBefore, totalsAfter, censusAfter, lifecycle;
            public bool done;
            public readonly List<string> failures = new List<string>();

            public void Expect(bool ok, string what)
            {
                if (ok)
                    return;
                if (failureCount++ < MaxListedFailures)
                    failures.Add($"round {round} {phase}: {what}");
            }

            public override string ToString()
            {
                var text = new StringBuilder(done ? "done" : "running");
                text.Append($" round={Math.Min(round, rounds)}/{rounds} phase={phase} failures={failureCount}\n");
                text.Append($"add: maxMs={maxAddMs} avgMs={(round > 0 ? totalAddMs / Math.Max(1, Math.Min(round, rounds)) : 0)}");
                text.Append($" indicatorLeadFrames={(minIndicatorLead == int.MaxValue ? 0 : minIndicatorLead)}..{(maxIndicatorLead == int.MaxValue ? 0 : maxIndicatorLead)}");
                text.Append($" highlightedMaterials={highlightedMaterials} pulsedMaterials={pulsedMaterials}\n");
                text.Append($"lifecycle: {lifecycle}\n");
                text.Append($"before: {totalsBefore}\nafter:  {totalsAfter}\ncensus: {censusAfter}");
                foreach (var failure in failures)
                    text.Append("\n" + failure);
                return text.ToString();
            }
        }

        private static UiRun _uiRun;

        private static WindowManager Windows => Plugin.Instance?.Windows;

        /// <summary>ウィンドウを開いて tab (Items / Placements / Presets / Settings) を出す</summary>
        public static string OpenWindow(string tab)
        {
            var windows = Windows;
            if (windows == null)
                return "ウィンドウがありません";
            Plugin.Instance.IsWindowShown = true;
            if (!string.IsNullOrEmpty(tab))
                windows.MainWindow.SwitchTab((ExplorerWindow.Tab)Enum.Parse(typeof(ExplorerWindow.Tab), tab));
            return UiState();
        }

        public static string CloseWindow()
        {
            if (Plugin.Instance != null)
                Plugin.Instance.IsWindowShown = false;
            return UiState();
        }

        public static string UiState()
        {
            var windows = Windows;
            if (windows == null)
                return "ウィンドウがありません";
            var window = windows.MainWindow;
            return $"shown={Plugin.Instance.IsWindowShown} tab={window.CurrentTab} rect={window.windowRect} selected={Plugin.Placements.SelectedId}"
                + $" tool={windows.Gizmo.Tool} space={windows.Gizmo.Space} visibility={windows.Gizmo.Visibility} dragging={windows.Gizmo.IsDragging}"
                + $" highlighted={windows.Highlight.Originals.Count} shownItems={window.ShownItems.Count} icons={window.LiveIconCount}"
                + $" typing={windows.IsTyping} guardChecks={GameHotkeyGuard.TypingChecks} message={window.Message}";
        }

        /// <summary>
        /// 選んでいる配置のギズモで、画面上でいちばん長く見える軸の 0.7 の位置から 2 ピクセル横の点 (左下が原点のピクセル)。
        /// 軸の線の真上を避けるのは、視線を含む面ハンドルが線に潰れ、
        /// その延長の点を TransformGizmo が面の内側とみなして掴めなくなるため
        /// </summary>
        public static string GizmoHandlePoint()
        {
            var point = HandlePoint(out var error);
            return error ?? $"{point.x:F1},{point.y:F1}";
        }

        /// <summary>ギズモを screen (左下が原点のピクセル) で掴み、dx, dy だけ動かして離す。実際の入力と同じ GizmoDriver の手順を通す</summary>
        public static string DragGizmo(float x, float y, float dx, float dy)
        {
            var gizmo = Windows?.Gizmo;
            if (gizmo == null || !gizmo.Enabled)
                return "ウィンドウが開いていません";
            var start = new Vector2(x, y);
            if (!gizmo.TryGrab(start))
                return "ギズモを掴めませんでした";
            var id = gizmo.DraggingId;
            gizmo.DragTo(start + new Vector2(dx * 0.5f, dy * 0.5f));
            gizmo.DragTo(start + new Vector2(dx, dy));
            gizmo.EndDrag();
            var placed = Plugin.Placements.Find(id);
            return $"#{id} position={placed.Position.ToString("F4")} rotation={placed.Rotation.eulerAngles.ToString("F2")} scale={placed.Scale.ToString("F4")}";
        }

        public static string SetGizmoTool(string tool)
        {
            var gizmo = Windows?.Gizmo;
            if (gizmo == null)
                return "ウィンドウがありません";
            gizmo.Tool = (GizmoTool)Enum.Parse(typeof(GizmoTool), tool);
            return UiState();
        }

        /// <summary>
        /// 1 度だけ作られるオブジェクトを先に作り、ウィンドウを閉じた状態でシーン全体の数を控え、ウィンドウを開いて StartLifecycle を lifecycleRounds 周回したあと、
        /// UI の手順 (一覧から追加、ギズモのドラッグ、数値の入力、Undo と Redo、プリセットの保存と読込、全削除) を rounds 周回し、
        /// ウィンドウを閉じた次のフレームで Census とシーン全体の数を見る。結果は UiCycleReport で読む
        /// </summary>
        public static string StartUiCycle(int lifecycleRounds, int rounds)
        {
            var library = Plugin.Library;
            if (library == null || library.State != LibraryState.Ready || Windows == null)
                return "ライブラリの読み込みが終わっていません: " + Status();
            if (_uiRun != null && !_uiRun.done)
                return "実行中です";
            _uiRun = new UiRun { lifecycleRounds = lifecycleRounds, rounds = rounds };
            Plugin.Instance.StartCoroutine(UiCycle(_uiRun, Plugin.Placements, Windows));
            return "started";
        }

        public static string UiCycleReport() => _uiRun?.ToString() ?? "実行していません";

        private static IEnumerator UiCycle(UiRun run, PlacementManager manager, WindowManager windows)
        {
            var window = windows.MainWindow;
            run.phase = "warmup";
            var warmUp = CreateOneTimeObjects(manager, window);
            while (warmUp.MoveNext())
                yield return warmUp.Current;
            run.Expect(IsUiCensusZero(), "開始時の Census が 0 でない: " + Census());
            run.totalsBefore = SceneTotals();

            run.phase = "lifecycle";
            Plugin.Instance.IsWindowShown = true;
            window.SwitchTab(ExplorerWindow.Tab.Placements);
            var started = StartLifecycle(run.lifecycleRounds);
            run.Expect(started == "started", "StartLifecycle を始められない: " + started);
            while (_lifecycle != null && !_lifecycle.done)
                yield return null;
            run.lifecycle = _lifecycle?.ToString().Split('\n')[0];
            run.Expect(_lifecycle != null && _lifecycle.failureCount == 0, "StartLifecycle が失敗した: " + _lifecycle);

            try
            {
                for (run.round = 1; run.round <= run.rounds; run.round++)
                {
                    var round = UiRound(run, manager, windows);
                    while (round.MoveNext())
                        yield return round.Current;
                }
            }
            finally
            {
                Plugin.Presets.Delete(UiPreset);
            }

            run.phase = "close";
            Plugin.Instance.IsWindowShown = false;
            yield return null;
            run.censusAfter = Census();
            run.Expect(IsUiCensusZero(), "ウィンドウを閉じた次のフレームで Census が 0 でない: " + Census());
            run.totalsAfter = SceneTotals();
            run.Expect(SameMaterialAndTextureTotals(run.totalsBefore, run.totalsAfter), "シーン全体の Material か Texture2D の数が戻らない");
            run.phase = "end";
            run.done = true;
        }

        /// <summary>
        /// 初めて描いたときに 1 度だけ作られるもの (IMGUI のスタイルと組み込みのスキンのテクスチャ、ギズモのマテリアル、プラグインのルート) を、
        /// 見える配置と隠した配置を置いて 4 つのタブを 1 度ずつ描いて作り、配置を片付けてウィンドウを閉じる
        /// </summary>
        private static IEnumerator CreateOneTimeObjects(PlacementManager manager, ExplorerWindow window)
        {
            manager.Clear();
            Plugin.Instance.IsWindowShown = true;
            var shown = manager.Add(MenuPathOf(LifecycleMenus[0]), null, SpawnPoint.Default(), Quaternion.identity, out _);
            var hidden = manager.Add(MenuPathOf(LifecycleMenus[1]), null, SpawnPoint.Default(), Quaternion.identity, out _);
            if (shown != null && hidden != null)
            {
                manager.SetVisible(hidden.Id, false);
                manager.Select(shown.Id);
            }
            foreach (ExplorerWindow.Tab tab in Enum.GetValues(typeof(ExplorerWindow.Tab)))
            {
                window.SwitchTab(tab);
                yield return null;
                yield return null;
            }
            manager.Clear();
            Plugin.Instance.IsWindowShown = false;
            yield return null;
            yield return null;
        }

        private static IEnumerator UiRound(UiRun run, PlacementManager manager, WindowManager windows)
        {
            var window = windows.MainWindow;
            var menu = LifecycleMenus[(run.round - 1) % LifecycleMenus.Length];
            var path = MenuPathOf(menu);

            run.phase = "oracle";
            var oracle = ModelLoader.LoadFromMenu(path, Plugin.Library.Index, Plugin.Library.Textures);
            run.Expect(oracle.Instance != null, $"{menu} を読めない: {oracle.Error}");
            if (oracle.Instance == null)
                yield break;
            var expectedColors = oracle.Instance.Materials.Select(ColorOf).ToArray();
            oracle.Instance.Dispose();

            run.phase = "search";
            window.SwitchTab(ExplorerWindow.Tab.Items);
            window.SetSearch(menu, true);
            yield return null;
            var item = window.ShownItems.FirstOrDefault(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase));
            run.Expect(item != null, $"検索で {menu} が一覧に出ない (件数 {window.ShownItems.Count})");
            if (item == null)
                yield break;

            run.phase = "add";
            var before = manager.Placements.Count;
            window.RequestAdd(item);
            for (var frame = 0; frame < 10 && window.IsAddPending; frame++)
                yield return null;
            run.Expect(!window.IsAddPending && manager.Placements.Count == before + 1, "一覧から追加されない: " + window.Message);
            var placed = manager.Placements.LastOrDefault();
            if (placed == null || placed.Content == null)
                yield break;
            var lead = window.LastAddStartFrame - window.LastAddIndicatorFrame;
            run.Expect(lead >= 1, $"読み込み中の表示を描く前に読み込んだ (表示 {window.LastAddIndicatorFrame}、読込 {window.LastAddStartFrame})");
            run.minIndicatorLead = Math.Min(run.minIndicatorLead, lead);
            run.maxIndicatorLead = run.maxIndicatorLead == int.MaxValue ? lead : Math.Max(run.maxIndicatorLead, lead);
            run.maxAddMs = Math.Max(run.maxAddMs, window.LastAddMilliseconds);
            run.totalAddMs += window.LastAddMilliseconds;
            run.Expect(manager.SelectedId == placed.Id, "追加したものが選ばれない");
            var materials = placed.Content.Materials.ToArray();

            run.phase = "highlight";
            window.SwitchTab(ExplorerWindow.Tab.Placements);
            var pulsed = false;
            for (var frame = 0; frame < 30 && !pulsed; frame++)
            {
                yield return null;
                pulsed = Enumerable.Range(0, materials.Length).Any(i => !ColorOf(materials[i]).Equals(expectedColors[i]));
            }
            run.highlightedMaterials += windows.Highlight.Originals.Count;
            if (pulsed)
                run.pulsedMaterials += windows.Highlight.Originals.Count;
            run.Expect(pulsed || windows.Highlight.Originals.Count == 0, "選んだ配置が光らない");

            run.phase = "gizmo";
            windows.Gizmo.Tool = GizmoTool.Move;
            var grab = HandlePoint(out var handleError);
            run.Expect(handleError == null, "ギズモの点が取れない: " + handleError);
            var beforeDrag = manager.CaptureStates();
            var grabbed = windows.Gizmo.TryGrab(grab);
            run.Expect(grabbed, $"ギズモを掴めない ({grab})");
            if (!grabbed)
                yield break;
            windows.Gizmo.DragTo(grab + new Vector2(20f, 10f));
            windows.Gizmo.DragTo(grab + new Vector2(40f, 20f));
            windows.Gizmo.EndDrag();
            var afterDrag = manager.CaptureStates();
            run.Expect(!Bits(afterDrag.Last().Position, beforeDrag.Last().Position), "ギズモで動かない");
            ExpectWorldTransform(run, manager.Find(placed.Id));
            run.Expect(manager.Undo(), "ドラッグを Undo できない");
            ExpectStatesBits(run, manager, beforeDrag, "ドラッグの Undo");
            run.Expect(manager.Redo(), "ドラッグを Redo できない");
            ExpectStatesBits(run, manager, afterDrag, "ドラッグの Redo");

            run.phase = "numeric";
            placed = manager.Find(placed.Id);
            var beforeEdit = manager.CaptureStates();
            var basePosition = placed.Position;
            foreach (var dx in new[] { 0.1f, 0.12f, 0.125f })
                window.EditPose(placed.Id, basePosition + new Vector3(dx, 0f, 0f), placed.Rotation, placed.Scale, EditGesture.Typing, UiTypingControl);
            run.Expect(!manager.CanUndo, "打ち込みの途中で履歴が閉じた");
            yield return null;
            run.Expect(manager.CanUndo, "打ち込みが確定しない");
            var afterEdit = manager.CaptureStates();
            run.Expect(Bits(placed.Position, basePosition + new Vector3(0.125f, 0f, 0f)), "打ち込んだ値にならない");
            run.Expect(manager.Undo(), "打ち込みを Undo できない");
            ExpectStatesBits(run, manager, beforeEdit, "打ち込み 3 回の Undo 1 回");
            run.Expect(manager.Redo(), "打ち込みを Redo できない");
            ExpectStatesBits(run, manager, afterEdit, "打ち込みの Redo");

            run.phase = "deselect";
            manager.Select(0);
            run.Expect(windows.Highlight.Originals.Count == 0, "選択を外しても光らせたまま");
            run.Expect(materials.Select(ColorOf).SequenceEqual(expectedColors), "選択を外したあとの色が元と違う");
            manager.Select(placed.Id);
            yield return null;

            run.phase = "preset";
            window.SwitchTab(ExplorerWindow.Tab.Presets);
            var saved = manager.CaptureStates();
            var savedLocal = manager.Placements.ToDictionary(p => p.Id,
                p => (p.Wrapper.transform.localPosition, p.Wrapper.transform.localRotation, p.Wrapper.transform.localScale));
            run.Expect(window.SavePreset(UiPreset) == null, "プリセットを保存できない: " + window.Message);
            manager.DeleteAll();
            yield return null;
            run.Expect(IsUiCensusZero(), "全削除の次のフレームで Census が 0 でない: " + Census());
            run.Expect(window.LoadPreset(UiPreset) == null, "プリセットを読めない: " + window.Message);
            var restored = manager.CaptureStates();
            run.Expect(restored.Length == saved.Length && saved.Zip(restored, BitsEqual).All(x => x), "読んだ状態が保存時とビット単位で違う");
            foreach (var p in manager.Placements)
            {
                var t = p.Wrapper.transform;
                var local = savedLocal[p.Id];
                run.Expect(Bits(t.localPosition, local.Item1) && Bits(t.localRotation, local.Item2) && Bits(t.localScale, local.Item3),
                    $"Id {p.Id} の Transform が保存時と違う");
            }
            manager.Select(manager.Placements.Last().Id);
            yield return null;
            var reloaded = manager.Placements.Last();
            run.Expect(windows.Highlight.Originals.Count > 0 || reloaded.Content.Materials.All(m => !m.HasProperty("_Color")), "読んだ配置が光らない");

            run.phase = "delete";
            window.SwitchTab(ExplorerWindow.Tab.Placements);
            manager.DeleteAll();
            run.Expect(windows.Highlight.Originals.Count == 0, "全削除のあとも光らせたまま");
            yield return null;
            run.Expect(IsUiCensusZero(), "全削除の次のフレームで Census が 0 でない: " + Census());
        }

        private static Vector2 HandlePoint(out string error)
        {
            error = null;
            var camera = Camera.main;
            var placed = Plugin.Placements?.Find(Plugin.Placements.SelectedId);
            if (camera == null || placed == null)
            {
                error = "カメラか選択中の配置がありません";
                return default;
            }
            var wrapper = placed.Wrapper.transform;
            var origin = wrapper.position;
            var size = TransformGizmo.CalcGizmoSize(camera, origin) * 0.5f;
            var space = Windows.Gizmo.Space;
            var axes = space == GizmoSpace.Local
                ? new[] { wrapper.right, wrapper.up, wrapper.forward }
                : new[] { Vector3.right, Vector3.up, Vector3.forward };
            Vector2 o = camera.WorldToScreenPoint(origin);
            var best = axes
                .Select(axis => (Vector2)camera.WorldToScreenPoint(origin + axis * size))
                .OrderByDescending(tip => (tip - o).sqrMagnitude)
                .First();
            var along = best - o;
            var across = new Vector2(-along.y, along.x).normalized * 2f;
            return Vector2.Lerp(o, best, 0.7f) + across;
        }

        private static Color ColorOf(Material material) => material.HasProperty("_Color") ? material.GetColor("_Color") : Color.clear;

        private static void ExpectStatesBits(UiRun run, PlacementManager manager, PlacementState[] expected, string what)
        {
            var actual = manager.CaptureStates();
            run.Expect(actual.Length == expected.Length && expected.Zip(actual, BitsEqual).All(x => x), what + " の状態が記録とビット単位で違う");
        }

        private static void ExpectWorldTransform(UiRun run, PlacedModel placed)
        {
            var t = placed.Wrapper.transform;
            run.Expect(Bits(t.localPosition, placed.Position) && Bits(t.localScale, placed.Scale), $"Id {placed.Id} の Wrapper の位置か拡縮が状態と違う");
        }

        private static bool IsUiCensusZero() => IsCensusZero() && CountIcons() == 0 && (Windows?.MainWindow.LiveIconCount ?? 0) == 0;

        private static int CountIcons()
        {
            return Resources.FindObjectsOfTypeAll<Texture2D>().Count(t => t.name.StartsWith(ObjectNames.Icon, StringComparison.Ordinal));
        }

        private static bool SameMaterialAndTextureTotals(string a, string b)
        {
            string Pick(string totals) => string.Join(" ", totals.Split(' ').Where(p => p.StartsWith("material=") || p.StartsWith("texture2D=")));
            return a != null && b != null && Pick(a) == Pick(b);
        }
    }
}
