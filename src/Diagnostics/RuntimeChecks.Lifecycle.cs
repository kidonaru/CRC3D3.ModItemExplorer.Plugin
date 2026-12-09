using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static partial class RuntimeChecks
    {
        private const string LifecyclePreset = "__lifecycle_check";
        private const string AttachBone = "Bip01 Head";

        /// <summary>runtime-report.md の代表。不透明、アウトライン、半透明、カットアウト、Unlit</summary>
        private static readonly string[] LifecycleMenus =
        {
            "ck_水飲み器.menu",
            "2206_bus_stop_i_.menu",
            "accnip_awa2_i_.menu",
            "SKB_maid_16_accKubiwa_i_.menu",
            "kb-Hoshino_acchat_i_.menu",
        };

        private sealed class LifecycleRun
        {
            public int rounds, round, failureCount, maxRotationUlp, renderSamples;
            public string phase = "start", spawn, totalsBefore, totalsAfter;
            public bool done;
            public float keepWorldMeters, keepWorldDegrees, followMeters, renderFollowMeters;
            public float minBoneMove = float.MaxValue, maxBoneMove;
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
                text.Append($" round={Math.Min(round, rounds)}/{rounds} phase={phase} failures={failureCount} spawn={spawn}\n");
                text.Append($"rotationUlp(state→Transform)={maxRotationUlp} keepWorld={keepWorldMeters:E2}m/{keepWorldDegrees:E2}deg");
                text.Append($" follow={followMeters:E2}m renderFollow={renderFollowMeters:E2}m samples={renderSamples}");
                text.Append($" boneMove={(maxBoneMove > 0 ? minBoneMove : 0f):F4}..{maxBoneMove:F4}m\n");
                text.Append($"before: {totalsBefore}\nafter:  {totalsAfter}");
                foreach (var failure in failures)
                    text.Append("\n" + failure);
                return text.ToString();
            }
        }

        private static LifecycleRun _lifecycle;

        /// <summary>
        /// PlacementManager だけを通して、置く、動かす、アタッチしてキャラを動かす、Undo と Redo、プリセットの保存、
        /// 全削除、プリセットの読込を rounds 回繰り返し、復元した状態を保存時と比べる。
        /// 今の配置と履歴は消える。進み具合と結果は LifecycleReport で読む
        /// </summary>
        public static string StartLifecycle(int rounds)
        {
            var library = Plugin.Library;
            if (library == null || library.State != LibraryState.Ready || Plugin.Placements == null)
                return "ライブラリの読み込みが終わっていません: " + Status();
            if (_lifecycle != null && !_lifecycle.done)
                return "実行中です";
            var ambiguous = LifecycleMenus.Where(m => library.Index.PathsOf(m).Count != 1).ToList();
            if (ambiguous.Count > 0)
                return "索引で 1 つに決まらない .menu があります: " + string.Join(", ", ambiguous);
            _lifecycle = new LifecycleRun { rounds = rounds };
            Plugin.Instance.StartCoroutine(Lifecycle(_lifecycle, Plugin.Placements));
            return "started";
        }

        public static string LifecycleReport() => _lifecycle?.ToString() ?? "実行していません";

        /// <summary>代表の .menu を置いて 1 体目をキャラにアタッチし、Census を返す。シーンの切り替えの確認に使う</summary>
        public static string PlaceSamples()
        {
            var manager = Plugin.Placements;
            if (manager == null)
                return "プラグインの初期化が終わっていません";
            var spawn = SpawnPoint.Default();
            var first = 0;
            foreach (var menu in LifecycleMenus)
            {
                var placed = manager.Add(MenuPathOf(menu), null, spawn + new Vector3(manager.Placements.Count * 0.5f, 0f, 0f), Quaternion.identity, out var error);
                if (placed == null)
                    return error;
                if (first == 0)
                    first = placed.Id;
            }
            var chara = AttachCandidate(spawn);
            if (chara == null || !manager.Attach(first, new AttachTarget(chara.status.guid, AttachBone), out _))
                return "アタッチできませんでした";
            return Census();
        }

        /// <summary>
        /// 回転の表し方を決めるための計測。Transform に入れた四元数を読み戻したときのずれ、
        /// オイラー角を経由したときのずれ、XmlConvert で float を文字列にして戻したときのずれを数える
        /// </summary>
        public static string TransformExactness(int samples, int seed)
        {
            var rng = new System.Random(seed);
            var probe = new GameObject(TextureStore.NamePrefix + "exactness").transform;
            int setGetChanged = 0, resetChanged = 0, viaEulerChanged = 0, maxUlp = 0, xmlChanged = 0;
            try
            {
                for (var i = 0; i < samples; i++)
                {
                    var q = Quaternion.Euler(Rand(rng, -360f, 360f), Rand(rng, -360f, 360f), Rand(rng, -360f, 360f));
                    probe.localRotation = q;
                    var read = probe.localRotation;
                    if (!Bits(read, q))
                        setGetChanged++;
                    maxUlp = Math.Max(maxUlp, Ulp(read, q));
                    probe.localRotation = read;
                    if (!Bits(probe.localRotation, read))
                        resetChanged++;
                    if (!Bits(Quaternion.Euler(q.eulerAngles), q))
                        viaEulerChanged++;
                    var bits = new byte[4];
                    rng.NextBytes(bits);
                    var f = BitConverter.ToSingle(bits, 0);
                    if (!float.IsNaN(f) && BitConverter.SingleToInt32Bits(XmlConvert.ToSingle(XmlConvert.ToString(f))) != BitConverter.SingleToInt32Bits(f))
                        xmlChanged++;
                }
            }
            finally
            {
                UnityEngine.Object.Destroy(probe.gameObject);
            }
            return $"samples={samples} quaternionSetGetChanged={setGetChanged} maxUlp={maxUlp} setAgainChanged={resetChanged}"
                + $" viaEulerChanged={viaEulerChanged} xmlFloatChanged={xmlChanged}";
        }

        private static IEnumerator Lifecycle(LifecycleRun run, PlacementManager manager)
        {
            manager.Clear();
            yield return null;
            run.Expect(IsCensusZero(), "開始時の Census が 0 でない: " + Census());
            run.totalsBefore = SceneTotals();
            RenderPipelineManager.beginContextRendering += MeasureRenderFollow;
            try
            {
                for (run.round = 1; run.round <= run.rounds; run.round++)
                {
                    var round = Round(run, manager);
                    while (round.MoveNext())
                        yield return round.Current;
                }
            }
            finally
            {
                RenderPipelineManager.beginContextRendering -= MeasureRenderFollow;
                Plugin.Presets.Delete(LifecyclePreset);
                manager.Clear();
            }
            run.phase = "end";
            yield return null;
            run.Expect(IsCensusZero(), "終了後の Census が 0 でない: " + Census());
            run.totalsAfter = SceneTotals();
            run.done = true;
        }

        private static IEnumerator Round(LifecycleRun run, PlacementManager manager)
        {
            var rng = new System.Random(run.round);
            var snapshots = new List<PlacementState[]> { manager.CaptureStates() };

            run.phase = "add";
            var spawn = SpawnPoint.Default();
            run.spawn = spawn.ToString("F3");
            var ids = new List<int>();
            foreach (var menu in LifecycleMenus)
            {
                var placed = manager.Add(MenuPathOf(menu), null, spawn + new Vector3(ids.Count * 0.5f, 0f, 0f), Quaternion.identity, out var error);
                run.Expect(placed?.Content != null, $"{menu} を置けない: {error}");
                if (placed == null)
                    yield break;
                ids.Add(placed.Id);
                snapshots.Add(manager.CaptureStates());
            }

            run.phase = "pose";
            foreach (var id in ids)
            {
                var position = spawn + new Vector3(Rand(rng, -2f, 2f), Rand(rng, 0f, 1.5f), Rand(rng, -2f, 2f));
                var rotation = Quaternion.Euler(Rand(rng, -180f, 180f), Rand(rng, -180f, 180f), Rand(rng, -180f, 180f));
                var scale = new Vector3(Rand(rng, 0.5f, 2f), Rand(rng, 0.5f, 2f), Rand(rng, 0.5f, 2f));
                manager.SetPose(id, position, rotation, scale);
                var placed = manager.Find(id);
                run.Expect(Bits(placed.Position, position) && Bits(placed.Rotation, rotation) && Bits(placed.Scale, scale), "SetPose の値がそのまま残らない");
                ExpectWorldTransform(run, placed);
                snapshots.Add(manager.CaptureStates());
            }
            manager.SetVisible(ids[1], false);
            run.Expect(!manager.Find(ids[1]).Wrapper.activeSelf, "非表示にならない");
            snapshots.Add(manager.CaptureStates());

            run.phase = "attach";
            var chara = AttachCandidate(spawn);
            run.Expect(chara != null, "アタッチできるキャラがいない");
            if (chara == null)
                yield break;
            var target = new AttachTarget(chara.status.guid, AttachBone);
            var attached = manager.Find(ids[0]);
            var wrapper = attached.Wrapper.transform;
            var (beforePosition, beforeRotation) = (wrapper.position, wrapper.rotation);
            run.Expect(manager.Attach(ids[0], target, out var attachError), "アタッチできない: " + attachError);
            RecordKeepWorld(run, wrapper, beforePosition, beforeRotation);
            snapshots.Add(manager.CaptureStates());
            for (var frame = 0; frame < 10; frame++)
            {
                yield return null;
                RecordFollow(run, attached);
            }

            var bone = attached.bone;
            var boneBefore = bone.position;
            var delta = new Vector3(0.25f, 0f, 0f);
            chara.transform.position += delta;
            yield return null;
            yield return null;
            var moved = Vector3.Distance(bone.position, boneBefore);
            run.minBoneMove = Math.Min(run.minBoneMove, moved);
            run.maxBoneMove = Math.Max(run.maxBoneMove, moved);
            RecordFollow(run, attached);
            chara.transform.position -= delta;
            yield return null;
            RecordFollow(run, attached);

            (beforePosition, beforeRotation) = (wrapper.position, wrapper.rotation);
            run.Expect(manager.Attach(ids[0], null, out _) && !attached.state.IsAttached, "アタッチを外せない");
            RecordKeepWorld(run, wrapper, beforePosition, beforeRotation);
            snapshots.Add(manager.CaptureStates());

            run.phase = "undo";
            for (var k = snapshots.Count - 2; k >= 0; k--)
            {
                run.Expect(manager.Undo(), "Undo できない");
                ExpectStates(run, manager, snapshots[k], $"Undo して {k} 番目");
            }
            run.phase = "redo";
            for (var k = 1; k < snapshots.Count; k++)
            {
                run.Expect(manager.Redo(), "Redo できない");
                ExpectStates(run, manager, snapshots[k], $"Redo して {k} 番目");
            }
            run.Expect(!manager.CanRedo, "Redo が残っている");
            manager.Attach(ids[0], target, out _);
            yield return null;

            run.phase = "preset";
            var saved = manager.CaptureStates();
            var savedLocal = manager.Placements.ToDictionary(p => p.Id,
                p => (p.Wrapper.transform.localPosition, p.Wrapper.transform.localRotation, p.Wrapper.transform.localScale));
            run.Expect(Plugin.Presets.Save(LifecyclePreset, saved) == null, "プリセットを保存できない");
            manager.DeleteAll();
            run.Expect(manager.Placements.Count == 0, "全削除で消えない");
            yield return null;
            run.Expect(IsCensusZero(), "全削除の次のフレームで Census が 0 でない: " + Census());

            var loaded = Plugin.Presets.Load(LifecyclePreset, out var loadError);
            run.Expect(loaded != null, "プリセットを読めない: " + loadError);
            if (loaded == null)
                yield break;
            run.Expect(loaded.Length == saved.Length && saved.Zip(loaded, BitsEqual).All(x => x), "XML を通した状態がビット単位で一致しない");
            manager.ReplaceAll(loaded, "プリセットの読込");
            ExpectRestored(run, manager, saved, savedLocal, "読込");
            yield return null;
            run.Expect(manager.Undo() && manager.Placements.Count == 0, "読込を Undo できない");
            yield return null;
            run.Expect(IsCensusZero(), "読込の Undo の次のフレームで Census が 0 でない: " + Census());
            run.Expect(manager.Redo(), "読込を Redo できない");
            ExpectRestored(run, manager, saved, savedLocal, "読込の Redo");

            if (run.round == 1)
            {
                run.phase = "missing";
                var orphans = saved.Select(s => s.Clone()).ToArray();
                var orphan = orphans.First(s => s.IsAttached);
                orphan.AttachCharacterGuid = "missing-character";
                manager.ReplaceAll(orphans, "アタッチ先なしの確認");
                var frozen = manager.Find(orphan.Id);
                var expected = orphan.BonePosition + orphan.BoneRotation * orphan.Position;
                run.Expect(frozen.AttachTargetMissing, "アタッチ先なしにならない");
                yield return null;
                yield return null;
                run.Expect(Vector3.Distance(frozen.Wrapper.transform.position, expected) < 1e-4f, "アタッチ先なしで最後の姿勢に止まらない");
                run.Expect(manager.Undo() && !manager.Find(orphan.Id).AttachTargetMissing, "アタッチ先なしを Undo で戻せない");
            }

            run.phase = "delete";
            manager.DeleteAll();
            yield return null;
            run.Expect(IsCensusZero(), "最後の全削除の次のフレームで Census が 0 でない: " + Census());
        }

        private static void ExpectStates(LifecycleRun run, PlacementManager manager, PlacementState[] expected, string what)
        {
            var actual = manager.CaptureStates();
            run.Expect(actual.Length == expected.Length && expected.Zip(actual, (e, a) => e.SameAs(a)).All(x => x), what + " の状態が記録と違う");
            foreach (var placed in manager.Placements)
                ExpectWorldTransform(run, placed);
        }

        private static void ExpectRestored(LifecycleRun run, PlacementManager manager, PlacementState[] saved,
            Dictionary<int, (Vector3 position, Quaternion rotation, Vector3 scale)> savedLocal, string what)
        {
            ExpectStates(run, manager, saved, what);
            foreach (var placed in manager.Placements)
            {
                run.Expect(placed.Content != null, $"{what}: {placed.MenuPath} を読み込めない: {placed.LoadError}");
                if (placed.state.IsAttached)
                {
                    RecordFollow(run, placed);
                    continue;
                }
                var t = placed.Wrapper.transform;
                var local = savedLocal[placed.Id];
                run.Expect(Bits(t.localPosition, local.position) && Bits(t.localRotation, local.rotation) && Bits(t.localScale, local.scale),
                    $"{what}: Id {placed.Id} の Transform が保存時と違う");
            }
        }

        private static void ExpectWorldTransform(LifecycleRun run, PlacedModel placed)
        {
            if (placed.state.IsAttached)
                return;
            var t = placed.Wrapper.transform;
            run.Expect(Bits(t.localPosition, placed.Position) && Bits(t.localScale, placed.Scale), $"Id {placed.Id} の Wrapper の位置か拡縮が状態と違う");
            run.maxRotationUlp = Math.Max(run.maxRotationUlp, Ulp(t.localRotation, placed.Rotation));
        }

        private static void RecordKeepWorld(LifecycleRun run, Transform wrapper, Vector3 position, Quaternion rotation)
        {
            run.keepWorldMeters = Math.Max(run.keepWorldMeters, Vector3.Distance(wrapper.position, position));
            run.keepWorldDegrees = Math.Max(run.keepWorldDegrees, Quaternion.Angle(wrapper.rotation, rotation));
        }

        private static void RecordFollow(LifecycleRun run, PlacedModel placed)
        {
            run.Expect(placed.bone != null && !placed.AttachTargetMissing, $"Id {placed.Id} のアタッチ先が見つからない");
            if (placed.bone != null)
                run.followMeters = Math.Max(run.followMeters, FollowError(placed));
        }

        private static float FollowError(PlacedModel placed)
        {
            return Vector3.Distance(placed.Wrapper.transform.position, placed.bone.position + placed.bone.rotation * placed.Position);
        }

        private static void MeasureRenderFollow(ScriptableRenderContext context, List<Camera> cameras)
        {
            var run = _lifecycle;
            var manager = Plugin.Placements;
            if (run == null || manager == null)
                return;
            foreach (var placed in manager.Placements)
            {
                if (!placed.state.IsAttached || placed.bone == null)
                    continue;
                run.renderFollowMeters = Math.Max(run.renderFollowMeters, FollowError(placed));
                run.renderSamples++;
            }
        }

        /// <summary>near に頭がいちばん近い、表示中のキャラ</summary>
        private static Maid AttachCandidate(Vector3 near)
        {
            var manager = GameMain.CharacterManager;
            if (manager == null)
                return null;
            return manager.allCharaList
                .Where(c => c != null && c.gameObject.activeInHierarchy && c.status != null && c.body0 != null && c.body0.GetBone(AttachBone) != null)
                .OrderBy(c => Vector3.Distance(c.body0.GetBone(AttachBone).position, near))
                .FirstOrDefault();
        }

        private static bool IsCensusZero()
        {
            var textures = Plugin.Library.Textures;
            return CountOurs<Mesh>() == 0 && CountOurs<Material>() == 0 && CountOurs<Texture2D>() == 0 && CountOurs<GameObject>() == 0
                && textures.LiveOwnedCount == 0 && textures.LiveBorrowedCount == 0;
        }

        /// <summary>名前に関係なく数えた、シーン全体の Unity のオブジェクトの数</summary>
        public static string SceneTotals()
        {
            return $"material={Resources.FindObjectsOfTypeAll<Material>().Length} texture2D={Resources.FindObjectsOfTypeAll<Texture2D>().Length}"
                + $" mesh={Resources.FindObjectsOfTypeAll<Mesh>().Length} gameObject={Resources.FindObjectsOfTypeAll<GameObject>().Length} frame={Time.frameCount}";
        }

        private static float Rand(System.Random rng, float min, float max) => (float)(min + rng.NextDouble() * (max - min));

        private static bool Bits(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

        private static bool Bits(Vector3 a, Vector3 b) => Bits(a.x, b.x) && Bits(a.y, b.y) && Bits(a.z, b.z);

        private static bool Bits(Quaternion a, Quaternion b) => Bits(a.x, b.x) && Bits(a.y, b.y) && Bits(a.z, b.z) && Bits(a.w, b.w);

        private static int Ulp(float a, float b) => Math.Abs(BitConverter.SingleToInt32Bits(a) - BitConverter.SingleToInt32Bits(b));

        private static int Ulp(Quaternion a, Quaternion b) => Math.Max(Math.Max(Ulp(a.x, b.x), Ulp(a.y, b.y)), Math.Max(Ulp(a.z, b.z), Ulp(a.w, b.w)));

        private static bool BitsEqual(PlacementState a, PlacementState b)
        {
            return a.SameAs(b) && Bits(a.Position, b.Position) && Bits(a.Rotation, b.Rotation) && Bits(a.Scale, b.Scale)
                && Bits(a.BonePosition, b.BonePosition) && Bits(a.BoneRotation, b.BoneRotation);
        }
    }
}
