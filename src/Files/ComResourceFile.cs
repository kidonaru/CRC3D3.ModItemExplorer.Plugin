using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal static class ComResourceBinary
    {
        public static void Align4(this BinaryReader reader)
        {
            var stream = reader.BaseStream;
            stream.Position = (stream.Position + 3) & ~3L;
        }

        public static int Count(this BinaryReader reader, int stride)
        {
            int n = reader.ReadInt32();
            if (n < 0 || n > (reader.BaseStream.Length - reader.BaseStream.Position) / stride)
                throw new InvalidDataException("COM3D2 のリソースのデータ長が不正です。");
            return n;
        }

        public static string AlignedString(this BinaryReader reader)
        {
            string value = Encoding.UTF8.GetString(reader.ReadBytes(reader.Count(1)));
            reader.Align4();
            return value;
        }

        public static long LocalId(this BinaryReader reader)
        {
            int file = reader.ReadInt32();
            long id = reader.ReadInt64();
            return file == 0 ? id : 0;
        }
    }

    internal sealed class ComResourceFile
    {
        private readonly Dictionary<long, (int type, long offset, int size)> _objects = new();
        private readonly List<string> _externals = new();
        private readonly string _path;

        public ComResourceFile(string path)
        {
            _path = path;
            using var reader = new BinaryReader(File.OpenRead(path));
            var stream = reader.BaseStream;
            stream.Position = 8;
            if (ReadBigEndian(reader, 4) != 22)
                throw new InvalidDataException($"未対応の Unity ファイル形式です。{path}");
            stream.Position = 16;
            if (reader.ReadByte() != 0) throw new InvalidDataException("ビッグエンディアンの Unity ファイルには対応していません。");
            stream.Position = 32;
            long start = ReadBigEndian(reader, 8);
            if (start < 48 || start > stream.Length) throw new InvalidDataException("Unity のデータ開始位置が不正です。");
            stream.Position = 48;
            var version = CString(reader);
            reader.ReadInt32();
            if (!version.StartsWith("2022.3.", StringComparison.Ordinal) || reader.ReadBoolean())
                throw new InvalidDataException($"未対応の Unity リソースです。{version}");

            var types = new int[reader.Count(23)];
            for (int i = 0; i < types.Length; i++)
            {
                types[i] = reader.ReadInt32();
                stream.Position += types[i] == 114 ? 35 : 19;
            }
            int count = reader.Count(24);
            reader.Align4();
            for (int i = 0; i < count; i++)
            {
                long id = reader.ReadInt64();
                long offset = checked(start + reader.ReadInt64());
                int size = reader.ReadInt32();
                int index = reader.ReadInt32();
                if (offset < start || size < 0 || offset > stream.Length - size || (uint)index >= types.Length)
                    throw new InvalidDataException($"Unity オブジェクトの位置が不正です。{path} ({id})");
                _objects.Add(id, (types[index], offset, size));
            }
            int scripts = reader.Count(12);
            stream.Position += scripts * 12L;
            int files = reader.Count(22);
            for (int i = 0; i < files; i++)
            {
                CString(reader);
                stream.Position += 20;
                _externals.Add(CString(reader));
            }
        }

        private static long ReadBigEndian(BinaryReader reader, int bytes)
        {
            long value = 0;
            for (int i = 0; i < bytes; i++)
                value = (value << 8) | reader.ReadByte();
            return value;
        }

        private static string CString(BinaryReader reader)
        {
            var bytes = new List<byte>();
            byte b;
            while ((b = reader.ReadByte()) != 0)
            {
                if (bytes.Count == 4096) throw new InvalidDataException("リソース名が長すぎます。");
                bytes.Add(b);
            }
            return Encoding.UTF8.GetString(bytes.ToArray());
        }

        public FileStream Open() => File.OpenRead(_path);
        public int TypeOf(long id) => _objects.TryGetValue(id, out var entry) ? entry.type : 0;

        public BinaryReader Read(Stream stream, long id, int type)
        {
            if (!_objects.TryGetValue(id, out var entry) || entry.type != type)
                throw new InvalidDataException($"Unity オブジェクトが見つかりません。{id} (型 {type})");
            stream.Position = entry.offset;
            using var source = new BinaryReader(stream, Encoding.UTF8, true);
            var bytes = source.ReadBytes(entry.size);
            if (bytes.Length != entry.size) throw new EndOfStreamException("Unity オブジェクトが途中で切れています。");
            return new BinaryReader(new MemoryStream(bytes, false));
        }

        public Dictionary<string, long> ResourcePaths()
        {
            var paths = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            int fileId = _externals.FindIndex(x => x == "resources.assets") + 1;
            if (fileId == 0) return paths;
            using var stream = Open();
            foreach (var pair in _objects)
            {
                if (pair.Value.type != 147) continue;
                using var reader = Read(stream, pair.Key, 147);
                int count = reader.Count(16);
                for (int i = 0; i < count; i++)
                {
                    string key = reader.AlignedString();
                    int file = reader.ReadInt32();
                    long id = reader.ReadInt64();
                    if (file == fileId) paths[key] = id;
                }
            }
            return paths;
        }
    }
}
