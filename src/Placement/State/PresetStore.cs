using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    [XmlRoot("PlacementPreset")]
    public sealed class PresetFile
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public PlacementState[] Placements = new PlacementState[0];
    }

    /// <summary>配置プリセットを 1 つ 1 ファイル (&lt;名前&gt;.xml) で読み書きする</summary>
    public sealed class PresetStore
    {
        private const string Extension = ".xml";

        private static readonly XmlSerializer Serializer = CreateSerializer();

        public string Directory { get; }

        public PresetStore(string directory)
        {
            Directory = directory;
        }

        /// <summary>名前の順。フォルダーが無ければ空</summary>
        public IReadOnlyList<string> Names()
        {
            if (!System.IO.Directory.Exists(Directory))
                return new string[0];
            return System.IO.Directory.GetFiles(Directory, "*" + Extension)
                .Select(Path.GetFileNameWithoutExtension)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        /// <summary>.tmp に書いてから置き換える。失敗したら理由を返し、前のファイルは残す</summary>
        public string Save(string name, IEnumerable<PlacementState> states)
        {
            var nameError = CheckName(name);
            if (nameError != null)
                return nameError;
            var path = PathOf(name);
            var tmp = path + ".tmp";
            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                using (var stream = File.Create(tmp))
                    Serializer.Serialize(stream, new PresetFile { Placements = states.ToArray() });
                if (File.Exists(path))
                    File.Replace(tmp, path, null);
                else
                    File.Move(tmp, path);
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)
            {
                TryDelete(tmp);
                return $"プリセットを保存できませんでした: {path} ({e.Message})";
            }
        }

        /// <summary>失敗したら null を返し、理由を error に入れる</summary>
        public PlacementState[] Load(string name, out string error)
        {
            error = CheckName(name);
            if (error != null)
                return null;
            var path = PathOf(name);
            PresetFile file;
            try
            {
                using (var stream = File.OpenRead(path))
                    file = (PresetFile)Serializer.Deserialize(stream);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)
            {
                error = $"プリセットを読めませんでした: {path} ({e.Message})";
                return null;
            }
            if (file.Version != PresetFile.CurrentVersion)
            {
                error = $"対応していない版のプリセットです: {path} (版 {file.Version})";
                return null;
            }
            var states = file.Placements ?? new PlacementState[0];
            foreach (var state in states)
            {
                var problem = state == null ? "空の配置があります" : state.Normalize();
                if (problem != null)
                {
                    error = $"プリセットが壊れています: {path} ({problem})";
                    return null;
                }
            }
            var duplicate = states.GroupBy(s => s.Id).FirstOrDefault(g => g.Count() > 1);
            if (duplicate != null)
            {
                error = $"プリセットが壊れています: {path} (Id {duplicate.Key} が重複しています)";
                return null;
            }
            return states;
        }

        /// <summary>失敗したら理由を返す</summary>
        public string Delete(string name)
        {
            var nameError = CheckName(name);
            if (nameError != null)
                return nameError;
            try
            {
                File.Delete(PathOf(name));
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return $"プリセットを削除できませんでした: {name} ({e.Message})";
            }
        }

        private string PathOf(string name) => Path.Combine(Directory, name + Extension);

        private static string CheckName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Trim() != name || name.EndsWith(".", StringComparison.Ordinal)
                || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return $"プリセットの名前に使えない文字があります: \"{name}\"";
            return null;
        }

        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }
        }

        /// <summary>Quaternion.eulerAngles は読み書きできるプロパティなので、x・y・z・w だけを書くよう外す</summary>
        private static XmlSerializer CreateSerializer()
        {
            var overrides = new XmlAttributeOverrides();
            overrides.Add(typeof(Quaternion), nameof(Quaternion.eulerAngles), new XmlAttributes { XmlIgnore = true });
            return new XmlSerializer(typeof(PresetFile), overrides);
        }
    }
}
