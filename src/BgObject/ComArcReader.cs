using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed class ComArcReader : IDisposable
    {
        private readonly FileSystemArchive _archive = new FileSystemArchive();
        private readonly string _dataDir;
        public ComResources Resources { get; private set; }

        public ComArcReader(string root)
        {
            try
            {
                root = Path.GetFullPath(root);
                _dataDir = Path.Combine(root, "COM3D2x64_Data");
                if (!_archive.SetBaseDirectory(root))
                    throw new IOException($"COM3D2 のインストール先を開けませんでした。{root}");

                const string key = "m_strCM3D2Path=";
                var config = Path.Combine(root, "update.cfg");
                if (File.Exists(config))
                {
                    var legacy = File.ReadLines(config).FirstOrDefault(line => line.StartsWith(key, StringComparison.Ordinal))
                        ?.Substring(key.Length).Trim();
                    // 同名ファイルは後から登録する COM3D2 側を優先する。
                    if (!string.IsNullOrEmpty(legacy) && Directory.Exists(Path.Combine(legacy, "GameData")))
                        AddArchives(Path.Combine(legacy, "GameData"), "bg*.arc");
                }

                var data = Path.Combine(root, "GameData");
                AddArchives(data, "csv*.arc");
                AddArchives(data, "bg*.arc");

                void AddArchives(string directory, string pattern)
                {
                    foreach (var path in Directory.GetFiles(directory, pattern).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                        _archive.AddArchive(path);
                }
            }
            catch
            {
                _archive.Dispose();
                throw;
            }
        }

        public List<BgObjectInfo> ReadCatalog(Action<string> warn)
        {
            if (File.Exists(Path.Combine(_dataDir, "resources.assets")))
            {
                try
                {
                    Resources = new ComResources(_dataDir);
                }
                catch (Exception e)
                {
                    warn($"COM3D2 本体のリソース一覧を読めませんでした。{_dataDir} ({e.Message})");
                }
            }
            var files = _archive.GetFileListAtExtension(".nei")
                .Concat(_archive.GetFileListAtExtension(ModBgObjectCatalog.Extension))
                .Select(Path.GetFileName);
            return ComArcCatalog.Load(files, name => NeiReader.ReadRows(Read(name)), warn,
                path => Resources?.Find(path) ?? 0);
        }

        public byte[] Read(string filename)
        {
            using var file = _archive.FileOpen(filename);
            return file.ReadAll() ?? throw new FileNotFoundException($"アーカイブにファイルがありません。{filename}");
        }

        public void Dispose() => _archive.Dispose();
    }
}
