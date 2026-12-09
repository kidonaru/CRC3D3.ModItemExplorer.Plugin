using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

// csc は宣言のエラーがあるとメソッドの中身を調べずに止まるので、同じ引数でコンパイルを作り、全部のエラーを csc と同じ形で出す。
// 引数: <csc の引数を 1 行 1 つで書いたファイル> <プロジェクトのフォルダー>
if (args.Length != 2)
{
    Console.Error.WriteLine("使い方: PortDiagnostics <csc の引数のファイル> <プロジェクトのフォルダー>");
    return 2;
}

var baseDir = Path.GetFullPath(args[1]);
var parsed = CSharpCommandLineParser.Default.Parse(File.ReadAllLines(args[0]), baseDir, sdkDirectory: null);
var trees = parsed.SourceFiles.Select(f =>
{
    using var stream = File.OpenRead(f.Path);
    return CSharpSyntaxTree.ParseText(SourceText.From(stream), parsed.ParseOptions, f.Path);
});
var references = parsed.MetadataReferences.Select(r =>
    MetadataReference.CreateFromFile(Path.GetFullPath(Path.Combine(baseDir, r.Reference)), r.Properties));
var compilation = CSharpCompilation.Create(parsed.CompilationName, trees, references, parsed.CompilationOptions);

foreach (var d in compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
{
    var span = d.Location.GetLineSpan();
    var position = d.Location.IsInSource ? $"{span.Path}({span.StartLinePosition.Line + 1},{span.StartLinePosition.Character + 1}): " : "";
    Console.WriteLine($"{position}error {d.Id}: {d.GetMessage(CultureInfo.InvariantCulture)}");
}
return 0;
