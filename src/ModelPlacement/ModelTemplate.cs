using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal static class ModelHierarchy
    {
        public static List<(T model, int depth, int parentIndex, bool hasChildren)> Rows<T>(
            IEnumerable<T> models, Func<T, T> getParent, T root = null, ISet<T> collapsed = null) where T : class
        {
            var children = models.ToLookup(getParent);
            var rows = new List<(T, int, int, bool)>();
            void Visit(T model, int depth, int parentIndex)
            {
                var index = rows.Count;
                rows.Add((model, depth, parentIndex, children.Contains(model)));
                if (collapsed?.Contains(model) == true) return;
                foreach (var child in children[model])
                {
                    Visit(child, depth + 1, index);
                }
            }

            if (root != null)
            {
                Visit(root, 0, -1);
            }
            else
            {
                foreach (var model in children[null])
                {
                    Visit(model, 0, -1);
                }
            }
            return rows;
        }
    }

    public class ModelTemplate
    {
        public class Part
        {
            public int parentIndex;
            public ModelPlacementPresetItem model;
        }

        public List<Part> parts = new List<Part>();

        public static ModelTemplate Read(string path)
        {
            using var stream = File.OpenRead(path);
            var template = (ModelTemplate)new XmlSerializer(typeof(ModelTemplate)).Deserialize(stream);
            if (template.parts.Count < 2)
            {
                throw new InvalidDataException("親子モデルがありません。");
            }
            for (var i = 0; i < template.parts.Count; i++)
            {
                var part = template.parts[i];
                if (string.IsNullOrEmpty(part?.model?.fileName) ||
                    (i == 0 ? part.parentIndex != -1 : part.parentIndex < 0 || part.parentIndex >= i))
                {
                    throw new InvalidDataException("テンプレートのモデルまたは親子関係が不正です。");
                }
            }
            return template;
        }

        public void Save(string path)
        {
            using var stream = new MemoryStream();
            new XmlSerializer(typeof(ModelTemplate)).Serialize(stream, this);
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            stream.WriteTo(file);
        }
    }
}
