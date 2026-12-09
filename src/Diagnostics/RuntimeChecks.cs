using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>実機の検証で eval_csharp から呼ぶ。結果は短い文字列で返す。メインスレッドだけで使う</summary>
    public static partial class RuntimeChecks
    {
        private const string ErrorShaderName = "Hidden/InternalErrorShader";
        private const int MaxListedFailures = 5;

        private static ModFileIndex _sortedIndex;
        private static List<string> _sortedModels;

        public static string Status()
        {
            var library = Plugin.Library;
            if (library == null)
                return "ライブラリがありません";
            var index = library.Index;
            return $"state={library.State} progress={library.Processed}/{library.Total} roots={string.Join(";", index.Roots)}"
                + $" files={index.FileCount} menus={library.Catalog.Items.Count}"
                + $" texOwned={library.Textures.LiveOwnedCount} texBorrowed={library.Textures.LiveBorrowedCount}"
                + $" placed={Plugin.Placements?.Placements.Count}"
                + (library.Error != null ? $" error={library.Error}" : "");
        }

        private sealed class Tally
        {
            public int start, next, end, ok, parseFailures, buildFailures, exceptions, invalid, listed;
            public readonly List<string> lines = new List<string>();
            public readonly System.Diagnostics.Stopwatch elapsed = new System.Diagnostics.Stopwatch();

            public void AddFailure(string line)
            {
                if (listed++ < MaxListedFailures)
                    lines.Add(line);
            }

            public override string ToString()
            {
                var summary = $"range={start}..{next - 1}/{end} ok={ok} parseFail={parseFailures}"
                    + $" buildFail={buildFailures} exception={exceptions} invalid={invalid} ms={elapsed.ElapsedMilliseconds}";
                return lines.Count == 0 ? summary : summary + "\n" + string.Join("\n", lines);
            }
        }

        private static Tally _backgroundRun;
        private static int _backgroundBudgetMs;

        /// <summary>
        /// 索引の .model をパスの順に並べ、start から count 件を組み立てて Mesh を確かめ、すぐに片付ける。
        /// 解析の失敗はすべて、組み立ての失敗と Mesh の不正は先頭の数件を返す
        /// </summary>
        public static string ValidateModels(int start, int count)
        {
            var tally = NewTally(start, count, out var error);
            if (tally == null)
                return error;
            while (tally.next < tally.end)
                ValidateNext(tally);
            tally.elapsed.Stop();
            return tally.ToString();
        }

        /// <summary>
        /// ValidateModels と同じ確認を、1 フレームに msPerFrame ミリ秒ずつ進める。
        /// 1 回の eval が長くなるのと、Destroy されないオブジェクトが 1 フレームに溜まるのを避ける
        /// </summary>
        public static string StartValidateModels(int start, int count, int msPerFrame)
        {
            var tally = NewTally(start, count, out var error);
            if (tally == null)
                return error;
            _backgroundRun = tally;
            _backgroundBudgetMs = msPerFrame;
            return $"started {start}..{tally.end - 1}";
        }

        /// <summary>StartValidateModels の進み具合と結果。終われば先頭に done を付ける</summary>
        public static string ValidationReport()
        {
            if (_backgroundRun == null)
                return "実行していません";
            return (_backgroundRun.next >= _backgroundRun.end ? "done " : "running ") + _backgroundRun;
        }

        /// <summary>Plugin.Update から毎フレーム呼ぶ</summary>
        internal static void Tick()
        {
            var tally = _backgroundRun;
            if (tally == null || tally.next >= tally.end)
                return;
            var frame = System.Diagnostics.Stopwatch.StartNew();
            while (tally.next < tally.end && frame.ElapsedMilliseconds < _backgroundBudgetMs)
                ValidateNext(tally);
            if (tally.next >= tally.end)
                tally.elapsed.Stop();
        }

        private static Tally NewTally(int start, int count, out string error)
        {
            error = null;
            var library = Plugin.Library;
            if (library == null || library.State != LibraryState.Ready)
            {
                error = "ライブラリの読み込みが終わっていません: " + Status();
                return null;
            }
            var index = library.Index;
            if (_sortedIndex != index)
            {
                _sortedModels = index.FilesWithExtension(".model").OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
                _sortedIndex = index;
            }
            var tally = new Tally { start = start, next = start, end = Math.Min(_sortedModels.Count, start + count) };
            tally.elapsed.Start();
            return tally;
        }

        private static void ValidateNext(Tally tally)
        {
            var library = Plugin.Library;
            var path = _sortedModels[tally.next++];
            ModelInstance instance = null;
            try
            {
                var parsed = ModelParser.Parse(File.ReadAllBytes(path));
                if (!parsed.Ok)
                {
                    tally.parseFailures++;
                    tally.lines.Add($"解析失敗 {path}: {parsed.Error}");
                    return;
                }
                var result = ModelLoader.LoadFromModel(path, _sortedIndex, library.Textures);
                if (!result.Ok)
                {
                    tally.buildFailures++;
                    tally.AddFailure($"組み立て失敗 {result.Error}");
                    return;
                }
                instance = result.Instance;
                var problem = CheckMesh(parsed.Value, instance);
                if (problem != null)
                {
                    tally.invalid++;
                    tally.AddFailure($"Mesh 不正 {path}: {problem}");
                    return;
                }
                tally.ok++;
            }
            catch (Exception e)
            {
                tally.exceptions++;
                tally.AddFailure($"例外 {path}: {e.GetType().Name}: {e.Message}");
            }
            finally
            {
                instance?.Dispose();
            }
        }

        /// <returns>問題が無ければ null</returns>
        private static string CheckMesh(ModelData model, ModelInstance instance)
        {
            var mesh = instance.Mesh;
            var vertexCount = mesh.vertexCount;
            if (vertexCount != model.Vertices.Length)
                return $"頂点数 {vertexCount} が .model の {model.Vertices.Length} と違う";
            if (mesh.subMeshCount != model.SubMeshTriangles.Length)
                return $"サブメッシュ数 {mesh.subMeshCount} が .model の {model.SubMeshTriangles.Length} と違う";
            for (var s = 0; s < mesh.subMeshCount; s++)
            {
                var triangles = mesh.GetTriangles(s);
                if (triangles.Length % 3 != 0)
                    return $"サブメッシュ {s} の添字の数 {triangles.Length} が 3 の倍数でない";
                if (triangles.Length != model.SubMeshTriangles[s].Length)
                    return $"サブメッシュ {s} の添字の数 {triangles.Length} が .model の {model.SubMeshTriangles[s].Length} と違う";
                foreach (var t in triangles)
                {
                    if (t < 0 || t >= vertexCount)
                        return $"サブメッシュ {s} の添字 {t} が頂点数 {vertexCount} の範囲外";
                }
            }
            var boneCount = instance.Renderer.bones.Length;
            if (mesh.bindposes.Length != boneCount)
                return $"bindposes の数 {mesh.bindposes.Length} が bones の数 {boneCount} と違う";
            var weights = mesh.boneWeights;
            if (weights.Length != vertexCount)
                return $"ボーンウェイトの数 {weights.Length} が頂点数 {vertexCount} と違う";
            for (var v = 0; v < weights.Length; v++)
            {
                var w = weights[v];
                if (w.boneIndex0 >= boneCount || w.boneIndex1 >= boneCount || w.boneIndex2 >= boneCount || w.boneIndex3 >= boneCount)
                    return $"頂点 {v} のボーン番号が bones の数 {boneCount} 以上";
                var sum = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                if (Math.Abs(sum - 1f) > 1e-2f)
                    return $"頂点 {v} のウェイトの合計が {sum}";
            }
            return null;
        }

        /// <summary>PlacementManager.Add で、見た目の底面の中心を (x, y, z) に置く。履歴に積む</summary>
        /// <param name="menuFileOrPath">.menu のフルパスか、索引で引くファイル名</param>
        public static string Place(string menuFileOrPath, float x, float y, float z, float rotY)
        {
            var manager = Plugin.Placements;
            if (manager == null)
                return "プラグインの初期化が終わっていません";
            var placed = manager.Add(MenuPathOf(menuFileOrPath), null, new Vector3(x, y, z), Quaternion.Euler(0, rotY, 0), out var error);
            if (placed == null)
                return error;
            var instance = placed.Content;
            var text = new StringBuilder($"#{placed.Id} {instance.Root.name} bounds={instance.Renderer.bounds}");
            foreach (var material in instance.Materials)
                text.Append($"\n  {material.name} {material.shader.name} rq={material.renderQueue} keywords={string.Join(",", material.shaderKeywords)}");
            return text.ToString();
        }

        private static string MenuPathOf(string menuFileOrPath)
        {
            return Path.IsPathRooted(menuFileOrPath) ? menuFileOrPath : Plugin.Library.Index.Resolve(menuFileOrPath, null) ?? menuFileOrPath;
        }

        /// <summary>PlacementManager の配置をすべて消す。履歴に積む</summary>
        public static string ClearPlaced()
        {
            var manager = Plugin.Placements;
            var count = manager?.Placements.Count ?? 0;
            manager?.DeleteAll();
            return $"cleared={count}";
        }

        /// <summary>名前が MIE: で始まる生きたオブジェクトの数、一覧のアイコンの数、描けないシェーダーのレンダラーの数</summary>
        public static string Census()
        {
            var library = Plugin.Library;
            var errorRenderers = 0;
            foreach (var renderer in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                if (!IsOurs(renderer.transform))
                    continue;
                if (renderer.sharedMaterials.Any(m => m == null || m.shader.name == ErrorShaderName || !m.shader.isSupported))
                    errorRenderers++;
            }
            return $"mesh={CountOurs<Mesh>()} material={CountOurs<Material>()} texture2D={CountOurs<Texture2D>()} gameObject={CountOurs<GameObject>()}"
                + $" texOwned={library?.Textures.LiveOwnedCount} texBorrowed={library?.Textures.LiveBorrowedCount}"
                + $" icons={CountIcons()} iconLive={Plugin.Instance?.Windows?.MainWindow.LiveIconCount}"
                + $" errorShaderRenderers={errorRenderers} frame={Time.frameCount}";
        }

        private static bool IsOurs(Transform transform)
        {
            for (var t = transform; t != null; t = t.parent)
            {
                if (t.name.StartsWith(TextureStore.NamePrefix, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static int CountOurs<T>() where T : UnityEngine.Object
        {
            return Resources.FindObjectsOfTypeAll<T>().Count(o => o.name.StartsWith(TextureStore.NamePrefix, StringComparison.Ordinal));
        }
    }
}
