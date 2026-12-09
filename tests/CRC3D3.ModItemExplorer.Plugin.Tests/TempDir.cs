using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    /// <summary>テストごとの作業フォルダー。Dispose でジャンクションを外してから消す</summary>
    internal sealed class TempDir : IDisposable
    {
        private readonly List<string> _junctions = new List<string>();

        public string Root { get; } = Path.Combine(Path.GetTempPath(), "MIE-Tests", Guid.NewGuid().ToString("N"));

        public TempDir()
        {
            Directory.CreateDirectory(Root);
        }

        public string Combine(string relative) => Path.Combine(Root, relative);

        public string File(string relative, byte[] content = null)
        {
            var path = Combine(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, content ?? new byte[] { 1 });
            return path;
        }

        public string Dir(string relative) => Directory.CreateDirectory(Combine(relative)).FullName;

        /// <summary>管理者権限の要らないディレクトリジャンクションを作る</summary>
        public string Junction(string relative, string target)
        {
            var link = Combine(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(link));
            var psi = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var p = Process.Start(psi))
            {
                p.WaitForExit();
                if (p.ExitCode != 0)
                    throw new InvalidOperationException("mklink に失敗しました: " + p.StandardError.ReadToEnd());
            }
            _junctions.Add(link);
            return link;
        }

        public void Dispose()
        {
            foreach (var link in _junctions)
            {
                if (Directory.Exists(link))
                    Directory.Delete(link);
            }
            if (Directory.Exists(Root))
                Directory.Delete(Root, true);
        }
    }
}
