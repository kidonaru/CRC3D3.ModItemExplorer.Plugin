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

        /// <summary>StartLifecycle で menus を省いたときに置く .menu</summary>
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
            placer.DeleteModel(placer.modelList[2]);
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

            // Undo と Redo で作り直した配置は別のインスタンスになるので、ここから先は今の一覧を使う
            models = placer.modelList;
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

            run.phase = "preset";
            var saved = Snapshot();
            placer.SavePreset(LifecyclePreset);
            placer.DeleteAll();
            yield return null;
            run.Expect(IsCensusZero(), "全削除の次のフレームの Census が 0 でない: " + Census());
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

        /// <summary>
        /// 置いて動かし、Undo 2 回と Redo 2 回で動かした後に戻ることと、
        /// 置いて消し、削除の Undo で作り直した配置が配置の Undo で消えることを確かめる。終わると initial の状態に戻す
        /// </summary>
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

        /// <summary>
        /// 同じ menu を 2 つ置いて片方を再読込し、再読込した方だけが Mod のテクスチャを読み直した別のテクスチャになることを確かめる
        /// </summary>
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

        /// <summary>配置の状態を名前の順に並べた文字列。float は往復できる形で書く</summary>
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
