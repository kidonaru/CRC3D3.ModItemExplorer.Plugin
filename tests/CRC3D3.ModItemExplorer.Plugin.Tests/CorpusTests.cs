using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    /// <summary>環境変数 MIE_CORPUS が無ければ飛ばす</summary>
    public sealed class CorpusFactAttribute : FactAttribute
    {
        public CorpusFactAttribute()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MIE_CORPUS")))
                Skip = "MIE_CORPUS に Mod フォルダーを ; 区切りで入れると実行する";
        }
    }

    /// <summary>
    /// 実際の Mod フォルダーの全ファイルを Formats で解析し、報告を Markdown で書く。
    /// 失敗の一覧は同じ名前の .failures.tsv にも書き、docs/experiments/proto/compare_failures.py で参照用スキャナーと突き合わせる
    /// </summary>
    public class CorpusTests
    {
        private static readonly string[] Extensions = { ".tex", ".mate", ".model", ".menu", ".pmat" };

        private sealed class FileResult
        {
            public string Path;
            public string Extension;
            public string Error;
            public TailKind Tail;
            public int TailBytes;
            public string Version;
            public string Detail;
            public Exception Unhandled;
        }

        [CorpusFact]
        public void ParsesWholeCorpus()
        {
            var roots = Environment.GetEnvironmentVariable("MIE_CORPUS").Split(';', StringSplitOptions.RemoveEmptyEntries);
            var reportPath = Environment.GetEnvironmentVariable("MIE_CORPUS_REPORT");
            if (string.IsNullOrEmpty(reportPath))
                reportPath = Path.Combine(AppContext.BaseDirectory, "corpus-report.md");
            var warnings = new ConcurrentQueue<string>();

            var sw = Stopwatch.StartNew();
            var index = ModFileIndexBuilder.Build(roots, warnings.Enqueue);
            var indexMs = sw.ElapsedMilliseconds;

            var files = Extensions.SelectMany(ext => index.FilesWithExtension(ext).Select(p => (path: p, ext))).ToList();
            var results = new ConcurrentBag<FileResult>();
            sw.Restart();
            Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = 8 }, f => results.Add(ParseFile(f.path, f.ext)));
            var parseMs = sw.ElapsedMilliseconds;

            var cacheDir = Path.Combine(Path.GetTempPath(), "MIE-Corpus-" + Guid.NewGuid().ToString("N"));
            var cachePath = Path.Combine(cacheDir, "menu.cache");
            var catalogWarnings = new List<string>();
            try
            {
                sw.Restart();
                var catalog = new MenuCatalogLoader(cachePath, catalogWarnings.Add).Load(index);
                var scanMs = sw.ElapsedMilliseconds;
                sw.Restart();
                var cached = MenuCache.Read(cachePath, catalogWarnings.Add);
                var cacheReadMs = sw.ElapsedMilliseconds;
                sw.Restart();
                MenuCache.Write(cachePath + ".copy", cached.Values.ToList());
                var cacheWriteMs = sw.ElapsedMilliseconds;
                sw.Restart();
                var reloaded = new MenuCatalogLoader(cachePath, catalogWarnings.Add).Load(index);
                var reloadMs = sw.ElapsedMilliseconds;

                Assert.Equal(catalog.Items.Select(i => i.Path), reloaded.Items.Select(i => i.Path));

                var report = BuildReport(roots, index, results.ToList(), warnings.ToList(), new[]
                {
                    ("索引の構築", indexMs, $"{index.FileCount:N0} ファイル、{index.NameCount:N0} 名"),
                    ("全形式の解析 (8 並列、読み込みを含む)", parseMs, $"{files.Count:N0} ファイル"),
                    (".menu の一覧の作成 (キャッシュ無し、キャッシュの書き込みを含む)", scanMs, $"{catalog.Items.Count:N0} 件が一覧に載る"),
                    ("キャッシュの読み込み", cacheReadMs, $"{cached.Count:N0} 件、{new FileInfo(cachePath).Length / 1024.0 / 1024.0:F1} MB"),
                    ("キャッシュの書き込み", cacheWriteMs, $"{cached.Count:N0} 件"),
                    (".menu の一覧の作成 (キャッシュあり)", reloadMs, "更新日時とサイズの確認を含む"),
                });
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
                File.WriteAllText(reportPath, report, new UTF8Encoding(false));
                File.WriteAllLines(Path.ChangeExtension(reportPath, ".failures.tsv"),
                    results.Where(r => r.Error != null || r.Unhandled != null).OrderBy(r => r.Path, StringComparer.OrdinalIgnoreCase)
                        .Select(r => $"{r.Path}\t{r.Extension}\t{r.Error ?? r.Unhandled.GetType().Name}"),
                    new UTF8Encoding(false));
            }
            finally
            {
                if (Directory.Exists(cacheDir))
                    Directory.Delete(cacheDir, true);
            }

            Assert.Empty(results.Where(r => r.Unhandled != null).Select(r => $"{r.Path}: {r.Unhandled}"));
        }

        private static FileResult ParseFile(string path, string ext)
        {
            var result = new FileResult { Path = path, Extension = ext };
            try
            {
                var data = File.ReadAllBytes(path);
                result.Version = ReadVersion(data);
                switch (ext)
                {
                    case ".tex":
                        Record(result, TexParser.Parse(data), v => $"{v.Format}");
                        break;
                    case ".mate":
                        Record(result, MateParser.Parse(data), v => null);
                        break;
                    case ".model":
                        Record(result, ModelParser.Parse(data), v => (v.MorphCount > 0 ? "morph " : "") + (v.HasSkinThickness ? "skinthickness" : ""));
                        break;
                    case ".menu":
                        Record(result, MenuParser.Parse(data), v => v.AddItems.Count > 0 ? "additem あり" : "additem 無し");
                        break;
                    case ".pmat":
                        Record(result, PmatParser.Parse(data), v => null);
                        break;
                }
            }
            catch (Exception e)
            {
                result.Unhandled = e;
            }
            return result;
        }

        private static void Record<T>(FileResult result, ParseResult<T> parsed, Func<T, string> detail)
        {
            result.Error = parsed.Error;
            result.Tail = parsed.Tail;
            result.TailBytes = parsed.TailBytes;
            if (parsed.Ok)
                result.Detail = detail(parsed.Value);
        }

        /// <summary>どの形式もヘッダーの文字列の次が版。解析の成否と無関係に分布を取るため自前で読む</summary>
        private static string ReadVersion(byte[] data)
        {
            try
            {
                using var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
                r.ReadString();
                return r.ReadInt32().ToString();
            }
            catch (Exception)
            {
                return "?";
            }
        }

        private static string BuildReport(string[] roots, ModFileIndex index, List<FileResult> results, List<string> warnings,
            (string label, long ms, string note)[] timings)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# コーパスの解析結果");
            sb.AppendLine();
            sb.AppendLine($"`CorpusTests` が {DateTime.Now:yyyy-MM-dd} に生成した。対象: {string.Join("、", roots.Select(r => $"`{r}`"))}");
            sb.AppendLine();
            sb.AppendLine("## 件数");
            sb.AppendLine();
            sb.AppendLine("| 形式 | 件数 | 成功 | 失敗 | 未処理の例外 | 残り None | 残り StaleOverwrite | 残り Unknown |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var ext in Extensions)
            {
                var r = results.Where(x => x.Extension == ext).ToList();
                var ok = r.Where(x => x.Error == null && x.Unhandled == null).ToList();
                sb.AppendLine($"| `{ext}` | {r.Count:N0} | {ok.Count:N0} | {r.Count(x => x.Error != null):N0} | {r.Count(x => x.Unhandled != null):N0} | " +
                              $"{ok.Count(x => x.Tail == TailKind.None):N0} | {ok.Count(x => x.Tail == TailKind.StaleOverwrite):N0} | {ok.Count(x => x.Tail == TailKind.Unknown):N0} |");
            }
            sb.AppendLine();
            sb.AppendLine("## 版と中身の分布 (成功したファイル)");
            sb.AppendLine();
            sb.AppendLine("| 形式 | 版 | 中身 |");
            sb.AppendLine("|---|---|---|");
            foreach (var ext in Extensions)
            {
                var ok = results.Where(x => x.Extension == ext && x.Error == null && x.Unhandled == null).ToList();
                sb.AppendLine($"| `{ext}` | {Distribution(ok.Select(x => x.Version))} | {Distribution(ok.Select(x => x.Detail).Where(d => !string.IsNullOrEmpty(d)))} |");
            }
            sb.AppendLine();
            sb.AppendLine("## 処理時間");
            sb.AppendLine();
            sb.AppendLine("| 処理 | 時間 | 備考 |");
            sb.AppendLine("|---|---|---|");
            foreach (var (label, ms, note) in timings)
                sb.AppendLine($"| {label} | {ms:N0} ms | {note} |");
            sb.AppendLine();
            sb.AppendLine("## 失敗したファイル");
            sb.AppendLine();
            foreach (var r in results.Where(x => x.Error != null || x.Unhandled != null).OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine($"- `{r.Path}` (版 {r.Version}): {r.Error ?? "未処理の例外 " + r.Unhandled.GetType().Name + ": " + r.Unhandled.Message}");
            sb.AppendLine();
            sb.AppendLine("## 残りが Unknown のファイルの例 (先頭 10 件)");
            sb.AppendLine();
            foreach (var r in results.Where(x => x.Error == null && x.Tail == TailKind.Unknown).OrderBy(x => x.Path, StringComparer.OrdinalIgnoreCase).Take(10))
                sb.AppendLine($"- `{r.Path}`: {r.TailBytes:N0} バイト");
            if (warnings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## 索引の警告");
                sb.AppendLine();
                foreach (var w in warnings)
                    sb.AppendLine($"- {w}");
            }
            return sb.ToString();
        }

        private static string Distribution(IEnumerable<string> values)
        {
            return string.Join("、", values.GroupBy(v => v).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}: {g.Count():N0}"));
        }
    }
}
