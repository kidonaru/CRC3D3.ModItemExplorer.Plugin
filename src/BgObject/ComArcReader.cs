using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed class ComArcReader : IDisposable
    {
        private readonly FileSystemArchive _archive = new FileSystemArchive();

        public ComArcReader(string root)
        {
            try
            {
                root = Path.GetFullPath(root);
                if (!_archive.SetBaseDirectory(root))
                    throw new IOException($"COM3D2 のインストール先を開けませんでした。{root}");

                var data = Path.Combine(root, "GameData");
                foreach (var pattern in new[] { "csv*.arc", "bg*.arc" })
                {
                    foreach (var path in Directory.GetFiles(data, pattern).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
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
            var files = _archive.GetFileListAtExtension(".nei")
                .Concat(_archive.GetFileListAtExtension(ModBgObjectCatalog.Extension))
                .Select(Path.GetFileName);
            return ComArcCatalog.Load(files, name => NeiReader.ReadRows(Read(name)), warn);
        }

        public byte[] Read(string filename)
        {
            using var file = _archive.FileOpen(filename);
            return file.ReadAll() ?? throw new FileNotFoundException($"アーカイブにファイルがありません。{filename}");
        }

        public void Dispose() => _archive.Dispose();
    }
}
