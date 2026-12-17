using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>実機の検証で eval_csharp から呼ぶ。結果は短い文字列で返す。メインスレッドだけで使う</summary>
    public static class RuntimeChecks
    {
        private const string ErrorShaderName = "Hidden/InternalErrorShader";
        private const string LifecyclePreset = "__lifecycle_check";
        private const string AttachBone = "Bip01 Head";
        private const int MaxListedFailures = 10;

        private static readonly string[] LifecycleMenus =
        {
            "ck_水飲み器.menu",
            "2206_bus_stop_i_.menu",
            "accnip_awa2_i_.menu",
            "SKB_maid_16_accKubiwa_i_.menu",
            "kb-Hoshino_acchat_i_.menu",
        };

        private static SelfModelPlacer placer => SelfModelPlacer.instance;
        private static ModItemManager modItemManager => ModItemManager.instance;

        public static string Status()
        {
            var index = modItemManager.modFileIndex;
            return $"loading={modItemManager.isLoading} state={modItemManager.loadState}"
                + $" progress={modItemManager.modMenuLoadedIndex}/{modItemManager.modMenuTotalCount}"
                + $" roots={(index != null ? string.Join(";", index.Roots) : "-")} files={index?.FileCount}"
                + $" modItems={CountMenuItems(modItemManager.modRootItem)} placed={placer.modelCount}";
        }

        public static string CheckPlacement()
        {
            var root = new GameObject("配置検証");
            var wall = new GameObject("配置検証の壁") { layer = LayerMask.NameToLayer("BackGround") };
            try
            {
                var origin = Vector3.up * 600f;
                wall.transform.position = origin;
                var front = wall.AddComponent<BoxCollider>();
                front.center = Vector3.forward * 0.5f;
                front.size = new Vector3(10f, 10f, 1f);
                var side = wall.AddComponent<BoxCollider>();
                side.center = Vector3.right * 0.75f;
                side.size = new Vector3(1f, 10f, 10f);
                Physics.SyncTransforms();

                var box = root.AddComponent<BoxCollider>();
                box.enabled = false;
                box.center = Vector3.left * 2f;
                box.size = new Vector3(1f, 1f, 2f);
                root.transform.SetPositionAndRotation(origin, Quaternion.Euler(0f, -90f, 0f));
                var ray = new Ray(origin + Vector3.back * 3f, Vector3.forward);
                if (!front.Raycast(ray, out var hit, 4f) || !SpawnPoint.TryFit(box, hit))
                    return "壁際に配置できません";
                var center = root.transform.TransformPoint(box.center) - origin;
                if ((center - new Vector3(-0.75f, 0f, -0.5f)).magnitude > 0.001f)
                    return "正面と横の壁に接していません " + center;

                side.enabled = false;
                root.transform.position = origin;
                if (!SpawnPoint.TryFit(box, hit) || Mathf.Abs(root.transform.position.x) > 0.001f)
                    return "無効な壁で位置がずれました";

                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.SetParent(root.transform, false);
                cube.layer = wall.layer;
                root.transform.SetPositionAndRotation(origin + Vector3.back * 3f, Quaternion.identity);
                root.transform.localScale = new Vector3(1f, 1f, 2f);
                Physics.SyncTransforms();
                var previous = root.transform.position;
                root.transform.position = origin + Vector3.forward * 3f;
                SpawnPoint.SnapMove(root.transform, previous);
                var snap = ConfigManager.instance.config.modelSnap;
                var expected = snap ? -1f : 3f;
                if (Mathf.Abs(root.transform.position.z - expected) > 0.001f)
                    return "移動時のスナップ位置が違います " + root.transform.position;
                previous = root.transform.position;
                root.transform.position += Vector3.forward;
                SpawnPoint.SnapMove(root.transform, previous);
                if (Mathf.Abs(root.transform.position.z - (snap ? -1f : 4f)) > 0.001f)
                    return "接触後の移動位置が違います " + root.transform.position;
                previous = root.transform.position;
                root.transform.position += Vector3.right;
                SpawnPoint.SnapMove(root.transform, previous);
                if (Mathf.Abs(root.transform.position.x - 1f) > 0.001f)
                    return "壁に沿って移動できません";

                root.transform.position = origin + Vector3.back * 3f;
                previous = root.transform.position;
                root.transform.position = origin;
                SpawnPoint.SnapMove(root.transform, previous, isGizmoDrag: true);
                if (Mathf.Abs(root.transform.position.z - (snap ? -1f : 0f)) > 0.001f)
                    return "ハンドル移動で壁の手前に止まりません";
                previous = root.transform.position;
                root.transform.position = origin + Vector3.forward * 3f;
                SpawnPoint.SnapMove(root.transform, previous, isGizmoDrag: true);
                if (Mathf.Abs(root.transform.position.z - 3f) > 0.001f)
                    return "ハンドルの移動先が壁を越えても動きません";

                side.center = Vector3.forward * 4.5f;
                side.size = front.size;
                side.enabled = true;
                Physics.SyncTransforms();
                previous = origin + Vector3.back;
                root.transform.position = origin + Vector3.forward * 4f;
                SpawnPoint.SnapMove(root.transform, previous, isGizmoDrag: true);
                if (Mathf.Abs(root.transform.position.z - (snap ? 3f : 4f)) > 0.001f)
                    return "手前の壁を越えた移動先で次の壁にスナップできません";
                return "成功";
            }
            finally
            {
                root.SetActive(false);
                wall.SetActive(false);
                UnityEngine.Object.Destroy(root);
                UnityEngine.Object.Destroy(wall);
            }
        }

        /// <summary>
        /// 名前が MIE: で始まる生きたオブジェクトの数、配置の数、TextureStore のテクスチャの数、一覧のアイコンの数、
        /// 描けないシェーダーのレンダラーの数
        /// </summary>
        public static string Census()
        {
            return $"mesh={CountOurs<Mesh>()} material={CountOurs<Material>()} texture2D={CountOurs<Texture2D>()}"
                + $" gameObject={CountOurs<GameObject>()} placed={placer.modelCount}"
                + $" texOwned={placer.textureStore.LiveOwnedCount} texBorrowed={placer.textureStore.LiveBorrowedCount}"
                + $" icons={CountIcons()} errorShaderRenderers={CountErrorRenderers()} frame={Time.frameCount}";
        }

        /// <summary>SelfModelPlacer.CreateModel で置き、作ったマテリアルのシェーダーを返す</summary>
        /// <param name="menuFileOrPath">.menu のフルパスか、索引で引くファイル名</param>
        public static string Place(string menuFileOrPath)
        {
            var path = MenuPathOf(menuFileOrPath);
            if (path == null)
            {
                return "索引にありません: " + menuFileOrPath;
            }

            var model = placer.CreateModel(Path.GetFileName(path), path, 0, true);
            if (model == null)
            {
                return "置けませんでした: " + path;
            }
            modItemManager.UpdateModelItems();

            var text = new StringBuilder(model.name);
            foreach (var renderer in ((GameObject)model.obj).GetComponentsInChildren<Renderer>(true))
            {
                text.Append($"\n  bounds={renderer.bounds}");
                foreach (var material in renderer.sharedMaterials)
                {
                    text.Append($"\n  {material?.name} {material?.shader.name} rq={material?.renderQueue}");
                }
            }
            return text.ToString();
        }

        private sealed class LifecycleRun
        {
            public int rounds, round, failureCount;
            public string phase = "start", totalsBefore, totalsAfter, attachScale;
            public bool done;
            public readonly List<string> failures = new List<string>();

            public void Expect(bool ok, string what)
            {
                if (ok)
                {
                    return;
                }
                if (failureCount++ < MaxListedFailures)
                {
                    failures.Add($"round {round} {phase}: {what}");
                }
            }

            public override string ToString()
            {
                var text = new StringBuilder(done ? "done" : "running");
                text.Append($" round={Math.Min(round, rounds)}/{rounds} phase={phase} failures={failureCount}\n");
                text.Append($"attach: {attachScale}\n");
                text.Append($"before: {totalsBefore}\nafter:  {totalsAfter}");
                foreach (var failure in failures)
                {
                    text.Append("\n" + failure);
                }
                return text.ToString();
            }
        }

        private static LifecycleRun _lifecycle;

        /// <summary>
        /// SelfModelPlacer と ModelPlacementHistory だけを通して、置く、動かす、隠す、キャラの頭にアタッチする、
        /// Undo と Redo、プリセットの保存と全削除と読込、外からの破棄、モデル再読込、全削除を rounds 回繰り返す。
        /// 各段の配置の状態を、Undo と Redo の後とプリセットの読込の後に比べる。今の配置と履歴は消える。
        /// menus は ; 区切りの .menu の名前 (省くと代表の 5 つ)。結果は LifecycleReport で読む
        /// </summary>
        public static string StartLifecycle(int rounds, string menus = null)
        {
            if (modItemManager.isLoading || modItemManager.modFileIndex == null)
            {
                return "一覧の読み込みが終わっていません: " + Status();
            }
            if (_lifecycle != null && !_lifecycle.done)
            {
                return "実行中です";
            }

            var names = menus != null ? menus.Split(';') : LifecycleMenus;
            var paths = new List<string>();
            foreach (var name in names)
            {
                var path = MenuPathOf(name);
                if (path == null)
                {
                    return "索引にありません: " + name;
                }
                paths.Add(path);
            }

            _lifecycle = new LifecycleRun { rounds = rounds };
            ModItemExplorer.instance.StartCoroutine(Lifecycle(_lifecycle, paths));
            return "started";
        }

        public static string LifecycleReport() => _lifecycle?.ToString() ?? "実行していません";

        private static IEnumerator Lifecycle(LifecycleRun run, List<string> paths)
        {
            placer.DeleteAll();
            yield return null;
            run.Expect(IsCensusZero(), "開始時の Census が 0 でない: " + Census());
            run.totalsBefore = SceneTotals();
            try
            {
                for (run.round = 1; run.round <= run.rounds; run.round++)
                {
                    var round = Round(run, paths);
                    while (round.MoveNext())
                    {
                        yield return round.Current;
                    }
                }
            }
            finally
            {
                placer.DeletePreset(LifecyclePreset);
                placer.DeleteAll();
                modItemManager.UpdateModelItems();
            }

            run.phase = "end";
            yield return null;
            run.Expect(IsCensusZero(), "終了後の Census が 0 でない: " + Census());
            run.totalsAfter = SceneTotals();
            run.done = true;
        }

        private static IEnumerator Round(LifecycleRun run, List<string> paths)
        {
            var rng = new System.Random(run.round);
            var history = placer.history;
            var snapshots = new List<string> { Snapshot() };

            run.phase = "collision";
            placer.ShowGamePreview("crc_odogu_salonscreen");
            var screen = placer.CommitPreview(0, true);
            run.Expect(screen != null, "スクリーンを配置できない");
            if (screen == null)
                yield break;

            var root = ((GameObject)screen.obj).transform;
            run.Expect(Quaternion.Angle(root.rotation, Quaternion.AngleAxis(placer.initialYaw, Vector3.up)) < 0.1f,
                "配置したモデルの向きが初期Y軸回転と違う");
            root.SetPositionAndRotation(Vector3.up * 600f, Quaternion.identity);
            placer.SetLayerType(screen, ModelLayerType.Charactor);
            Physics.SyncTransforms();
            var ray = new Ray(root.position + Vector3.up * 2f, Vector3.back);
            var mask = LayerMask.GetMask("BackGround");
            run.Expect(Physics.Raycast(ray, out var hit, 6f, mask, QueryTriggerInteraction.Ignore)
                && hit.transform.IsChildOf(root), "配置したスクリーンをレイが通り抜ける");
            screen.collisionEnabled = false;
            run.Expect(!Physics.Raycast(ray, 6f, mask, QueryTriggerInteraction.Ignore), "コリジョンを切ったスクリーンに当たる");
            screen.collisionEnabled = true;
            run.Expect(Physics.Raycast(ray, 6f, mask, QueryTriggerInteraction.Ignore), "コリジョンを戻したスクリーンを通り抜ける");
            placer.SetVisible(screen, false);
            run.Expect(!Physics.Raycast(ray, 6f, mask, QueryTriggerInteraction.Ignore), "非表示のスクリーンに当たる");
            placer.DeleteModel(screen);

            run.phase = "add";
            var models = new List<StudioModelStatWrapper>();
            foreach (var path in paths)
            {
                var model = placer.CreateModel(Path.GetFileName(path), path, 0, true);
                run.Expect(model != null, "置けない: " + path);
                if (model == null)
                {
                    yield break;
                }
                models.Add(model);
                snapshots.Add(Snapshot());
            }
            run.Expect(CountOurs<Mesh>() == models.Count, $"Mesh の数 {CountOurs<Mesh>()} が配置の数 {models.Count} と違う");

            run.phase = "create-undo";
            run.Expect(history.undoStack.Undo() != null, "配置を Undo できない");
            ExpectSnapshot(run, snapshots[snapshots.Count - 2], "配置を Undo した後");
            run.Expect(history.undoStack.Redo() != null, "配置を Redo できない");
            ExpectSnapshot(run, snapshots[snapshots.Count - 1], "配置を Redo した後");

            run.phase = "delete-undo";
            var added = Snapshot();
            placer.DeleteModel(placer.modelList[1]);
            var deleted = Snapshot();
            run.Expect(history.undoStack.Undo() != null, "削除を Undo できない");
            ExpectSnapshot(run, added, "削除を Undo した後");
            run.Expect(history.undoStack.Redo() != null, "削除を Redo できない");
            ExpectSnapshot(run, deleted, "削除を Redo した後");
            run.Expect(history.undoStack.Undo() != null, "削除をもう一度 Undo できない");
            ExpectSnapshot(run, added, "削除をもう一度 Undo した後");
            yield return null;

            run.phase = "recreate";
            ExpectRecreatedPlacementKeepsLaterEntries(run, paths[0], added);
            yield return null;

            models = placer.modelList;
            models[0].collisionEnabled = false;
            snapshots = new List<string> { Snapshot() };

            run.phase = "pose";
            history.UpdateTransformAggregation(placer.modelList, true);
            foreach (var model in models)
            {
                var item = placer.BuildPresetItem(model);
                item.posX += Rand(rng, -2f, 2f);
                item.posY += Rand(rng, 0f, 1.5f);
                item.posZ += Rand(rng, -2f, 2f);
                item.rotX = Rand(rng, -180f, 180f);
                item.rotY = Rand(rng, -180f, 180f);
                item.rotZ = Rand(rng, -180f, 180f);
                item.sclX = Rand(rng, 0.5f, 2f);
                item.sclY = Rand(rng, 0.5f, 2f);
                item.sclZ = Rand(rng, 0.5f, 2f);
                placer.ApplyTransform(model, item);
                run.Expect(Describe(placer.BuildPresetItem(model)) == Describe(item), "ApplyTransform の値がそのまま残らない: " + model.name);
                history.UpdateTransformAggregation(placer.modelList, true);
                snapshots.Add(Snapshot());
            }

            run.phase = "visible";
            placer.SetVisible(models[1], false);
            run.Expect(!((GameObject)models[1].obj).activeSelf, "非表示にならない");
            snapshots.Add(Snapshot());

            run.phase = "attach";
            var maids = MTEUtils.GetReadyMaidList();
            run.Expect(maids.Count > 0, "アタッチできるキャラがいない");
            if (maids.Count == 0)
            {
                yield break;
            }
            var maid = maids[0];
            var point = SelfModelPlacer.AttachPoints.Find(p => p.boneName == AttachBone);
            placer.Attach(models[0], maid, point);
            var wrapper = ((GameObject)models[0].obj).transform;
            run.Expect(wrapper.parent == maid.body0.GetBone(AttachBone), "頭のボーンの子にならない");
            run.attachScale = $"{MTEUtils.GetMaidName(maid)} bone.lossyScale={wrapper.parent.lossyScale.ToString("F4")}"
                + $" model.localScale={wrapper.localScale.ToString("F4")} model.lossyScale={wrapper.lossyScale.ToString("F4")}";
            snapshots.Add(Snapshot());
            yield return null;

            run.phase = "undo";
            for (var k = snapshots.Count - 2; k >= 0; k--)
            {
                run.Expect(history.undoStack.Undo() != null, "Undo できない");
                ExpectSnapshot(run, snapshots[k], $"Undo して {k} 番目");
            }

            run.phase = "redo";
            for (var k = 1; k < snapshots.Count; k++)
            {
                run.Expect(history.undoStack.Redo() != null, "Redo できない");
                ExpectSnapshot(run, snapshots[k], $"Redo して {k} 番目");
            }
            run.Expect(!history.undoStack.canRedo, "Redo が残っている");
            yield return null;

            run.phase = "template";
            var beforeAttach = Snapshot();
            run.Expect(placer.AttachToModel(models[1], models[0], ""), "親モデルに接続できない");
            var template = placer.BuildTemplate(models[0]);
            template.parts.Add(new ModelTemplate.Part { parentIndex = 1, model = template.parts[1].model });
            history.undoStack.Undo();
            ExpectSnapshot(run, beforeAttach, "親子接続を Undo した後");
            placer.ShowTemplatePreview(new ModelTemplateItem { template = template, itemPath = LifecyclePreset });
            var parent = placer.CommitPreview(0, true);
            run.Expect(parent != null && placer.modelCount == models.Count + 3, "親子と孫を配置できない");
            if (parent == null) yield break;
            var placed = Snapshot();
            placer.DeleteModel(parent);
            ExpectSnapshot(run, beforeAttach, "親モデルと子孫を削除した後");
            history.undoStack.Undo();
            ExpectSnapshot(run, placed, "親削除を Undo した後");
            history.undoStack.Redo();
            ExpectSnapshot(run, beforeAttach, "親削除を Redo した後");
            history.undoStack.Undo();
            ExpectSnapshot(run, placed, "親削除を再度 Undo した後");
            history.undoStack.Undo();
            ExpectSnapshot(run, beforeAttach, "テンプレート配置を Undo した後");
            history.undoStack.Redo();
            ExpectSnapshot(run, placed, "テンプレート配置を Redo した後");
            history.undoStack.Undo();
            ExpectSnapshot(run, beforeAttach, "テンプレート配置を再度 Undo した後");

            run.phase = "directory";
            ExpectDirectories(run, models[1]);
            ExpectSnapshot(run, beforeAttach, "ディレクトリ操作を Undo した後");

            run.phase = "preset";
            var saved = Snapshot();
            placer.SavePreset(LifecyclePreset);
            placer.DeleteAll();
            yield return null;
            run.Expect(IsCensusZero(), "全削除の次のフレームの Census が 0 でない: " + Census());
            run.Expect(!history.undoStack.canUndo && !history.undoStack.canRedo, "全削除後に履歴が残っている");
            run.Expect(placer.LoadPreset(LifecyclePreset), "プリセットを読めない");
            ExpectSnapshot(run, saved, "プリセットの読込の後");
            yield return null;

            run.phase = "destroy";
            var victim = placer.modelList.First(m => placer.GetAttachState(m) == null);
            var countBefore = placer.modelCount;
            UnityEngine.Object.Destroy((GameObject)victim.obj);
            yield return null;
            yield return null;
            run.Expect(placer.modelCount == countBefore - 1 && !placer.modelList.Contains(victim), "外から破棄した配置が一覧に残る");
            run.Expect(CountOurs<Mesh>() == placer.modelCount, $"外から破棄した後の Mesh の数 {CountOurs<Mesh>()} が配置の数 {placer.modelCount} と違う");

            run.phase = "reload";
            ExpectReload(run, paths[0]);
            yield return null;

            run.phase = "clear";
            placer.DeleteAll();
            yield return null;
            run.Expect(IsCensusZero(), "全削除の次のフレームの Census が 0 でない: " + Census());
        }

        private static void ExpectDirectories(LifecycleRun run, StudioModelStatWrapper model)
        {
            var undo = placer.history.undoStack;
            var root = placer.CreateDirectory("回廊");
            var child = placer.CreateDirectory("入口", root);
            var position = ((GameObject)model.obj).transform.position;
            run.Expect(placer.AttachToModel(model, child, ""), "ディレクトリに移せない");
            run.Expect(!placer.CanAttachToModel(root, child), "自分の子に移動できる");
            placer.RenameDirectory(child, "手前");
            var template = placer.BuildTemplate(root);
            run.Expect(template.parts.Count == 3 && template.parts[1].model.directoryName == "手前"
                && template.parts[2].parentIndex == 1, "テンプレートの階層が変わった");
            var grouped = Snapshot();
            var copy = placer.CopyModel(root);
            var copiedChild = placer.modelList.Single(m => placer.GetParentModel(m) == copy);
            var copiedModel = placer.modelList.Single(m => placer.GetParentModel(m) == copiedChild);
            run.Expect(copy != root && placer.selectedModel == copy && copiedChild.displayName == "手前"
                && copiedModel.obj != model.obj && placer.GetParentModel(model) == child,
                "コピーした階層が元の階層から独立していない");
            run.Expect(Vector3.Distance(position, ((GameObject)copiedModel.obj).transform.position) < 0.001f,
                "コピーで孫モデルの位置が変わった");
            var copied = Snapshot();
            undo.Undo();
            ExpectSnapshot(run, grouped, "コピーを Undo した後");
            undo.Redo();
            ExpectSnapshot(run, copied, "コピーを Redo した後");
            undo.Undo();
            placer.DeleteModel(root);
            run.Expect(placer.FindModelByName(root.name) == null && placer.FindModelByName(child.name) == null &&
                placer.FindModelByName(model.name) == null, "ディレクトリ削除後に中身が残っている");
            var deleted = Snapshot();
            undo.Undo();
            ExpectSnapshot(run, grouped, "ディレクトリ削除を Undo した後");
            undo.Redo();
            ExpectSnapshot(run, deleted, "ディレクトリ削除を Redo した後");
            undo.Undo();
            model = placer.FindModelByName(model.name);
            run.Expect(placer.GetParentModel(model)?.displayName == "手前", "削除の Undo で階層が戻らない");
            run.Expect(Vector3.Distance(position, ((GameObject)model.obj).transform.position) < 0.001f,
                "ディレクトリを介して移動するとモデルの位置が変わる");
            undo.Undo();
            run.Expect(placer.GetParentModel(model)?.displayName == "入口", "改名の Undo で名前が戻らない");
            undo.Undo();
            undo.Undo();
            undo.Undo();
        }

        private static void ExpectRecreatedPlacementKeepsLaterEntries(LifecycleRun run, string path, string initial)
        {
            var history = placer.history;
            var model = placer.CreateModel(Path.GetFileName(path), path, 0, true);
            run.Expect(model != null, "置けない: " + path);
            if (model == null)
            {
                return;
            }
            history.UpdateTransformAggregation(placer.modelList, true);
            var item = placer.BuildPresetItem(model);
            item.posX += 0.5f;
            item.rotY += 30f;
            placer.ApplyTransform(model, item);
            history.UpdateTransformAggregation(placer.modelList, true);
            var moved = Snapshot();

            run.Expect(history.undoStack.Undo() != null && history.undoStack.Undo() != null, "移動と配置を Undo できない");
            ExpectSnapshot(run, initial, "移動と配置を Undo した後");
            run.Expect(history.undoStack.Redo() != null && history.undoStack.Redo() != null, "配置と移動を Redo できない");
            ExpectSnapshot(run, moved, "配置と移動を Redo した後");
            history.undoStack.Undo();
            history.undoStack.Undo();
            ExpectSnapshot(run, initial, "もう一度 Undo した後");

            var other = placer.CreateModel(Path.GetFileName(path), path, 0, true);
            placer.DeleteModel(other);
            run.Expect(history.undoStack.Undo() != null, "削除を Undo できない");
            run.Expect(history.undoStack.Undo() != null, "配置を Undo できない");
            ExpectSnapshot(run, initial, "削除と配置を Undo した後");
        }

        private static void ExpectReload(LifecycleRun run, string path)
        {
            var reloaded = placer.CreateModel(Path.GetFileName(path), path, 0, true);
            var other = placer.CreateModel(Path.GetFileName(path), path, 0, true);
            run.Expect(reloaded != null && other != null, "置けない: " + path);
            if (reloaded == null || other == null)
            {
                return;
            }

            var ownedBefore = placer.textureStore.LiveOwnedCount;
            var otherBefore = TextureIds(other);
            var before = TextureIds(reloaded);
            run.Expect(placer.ReloadModel(reloaded), "再読込できない");
            var after = TextureIds(reloaded);
            var owned = before.Count(id => id.Value);
            run.Expect(after.Keys.Intersect(before.Where(id => id.Value).Select(id => id.Key)).Count() == 0,
                "再読込の後も Mod のテクスチャが同じもの");
            run.Expect(placer.textureStore.LiveOwnedCount == ownedBefore + owned,
                $"再読込の後の texOwned {placer.textureStore.LiveOwnedCount} が {ownedBefore} + {owned} でない");
            run.Expect(TextureIds(other).Keys.SequenceEqual(otherBefore.Keys), "再読込していない方のテクスチャが変わった");
        }

        /// <summary>モデルのマテリアルのテクスチャの InstanceID と、Mod から読んだもの (名前が MIE:) か</summary>
        private static Dictionary<int, bool> TextureIds(StudioModelStatWrapper model)
        {
            var ids = new Dictionary<int, bool>();
            foreach (var renderer in ((GameObject)model.obj).GetComponentsInChildren<Renderer>(true))
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null)
                    {
                        continue;
                    }
                    foreach (var name in material.GetTexturePropertyNames())
                    {
                        var texture = material.GetTexture(name);
                        if (texture != null)
                        {
                            ids[texture.GetInstanceID()] = texture.name.StartsWith(ObjectNames.Model, StringComparison.Ordinal);
                        }
                    }
                }
            }
            return ids;
        }

        private static void ExpectSnapshot(LifecycleRun run, string expected, string what)
        {
            var actual = Snapshot();
            run.Expect(actual == expected, $"{what} の状態が違う\n  期待: {expected}\n  実際: {actual}");
        }

        private static string Snapshot()
        {
            return string.Join(" | ", placer.modelList
                .Select(m => m.name + " " + Describe(placer.BuildPresetItem(m)))
                .OrderBy(s => s, StringComparer.Ordinal));
        }

        private static string Describe(ModelPlacementPresetItem item)
        {
            if (item == null)
            {
                return "(破棄済み)";
            }
            return string.Join(",", new[]
            {
                item.fileName, item.filePath, item.group.ToString(), item.visible.ToString(),
                item.collisionEnabled.ToString(), item.skyVisible.ToString(),
                F(item.posX), F(item.posY), F(item.posZ), F(item.rotX), F(item.rotY), F(item.rotZ),
                F(item.sclX), F(item.sclY), F(item.sclZ),
                item.attachMaidGuid, item.attachBoneName, item.attachModelName, item.layer.ToString(),
            });
        }

        private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static float Rand(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

        private static string MenuPathOf(string menuFileOrPath)
        {
            if (Path.IsPathRooted(menuFileOrPath))
            {
                return File.Exists(menuFileOrPath) ? menuFileOrPath : null;
            }
            return modItemManager.modFileIndex?.Resolve(menuFileOrPath, null);
        }

        private static bool IsCensusZero()
        {
            return CountOurs<Mesh>() == 0 && CountOurs<Material>() == 0 && CountOurs<Texture2D>() == 0
                && CountOurs<GameObject>() == 0 && placer.modelCount == 0
                && placer.textureStore.LiveOwnedCount == 0 && placer.textureStore.LiveBorrowedCount == 0;
        }

        private static string SceneTotals()
        {
            return $"materials={Resources.FindObjectsOfTypeAll<Material>().Length}"
                + $" texture2D={Resources.FindObjectsOfTypeAll<Texture2D>().Length}"
                + $" meshes={Resources.FindObjectsOfTypeAll<Mesh>().Length}";
        }

        private static int CountOurs<T>() where T : UnityEngine.Object
        {
            return Resources.FindObjectsOfTypeAll<T>().Count(o => o.name.StartsWith(ObjectNames.Model, StringComparison.Ordinal));
        }

        private static int CountIcons()
        {
            return Resources.FindObjectsOfTypeAll<Texture2D>().Count(o => o.name.StartsWith(ObjectNames.Icon, StringComparison.Ordinal));
        }

        private static int CountErrorRenderers()
        {
            var count = 0;
            foreach (var model in placer.modelList)
            {
                var go = model.obj as GameObject;
                if (go == null)
                {
                    continue;
                }
                foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.sharedMaterials.Any(m => m == null || m.shader.name == ErrorShaderName || !m.shader.isSupported))
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        private static int CountMenuItems(ModItemBase item)
        {
            if (item.children == null)
            {
                return item is MenuItem ? 1 : 0;
            }
            var count = 0;
            foreach (ModItemBase child in item.children)
            {
                count += CountMenuItems(child);
            }
            return count;
        }
    }
}
