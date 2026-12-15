using System.IO;
using System.Xml.Serialization;
using System.Collections.Generic;
using UnityEngine;

namespace ModItemExplorer
{
    public class PrefabCacheData
    {
        public const string DirectoryName = "ModItemExplorer/Prefabs-v1";

        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(PrefabCacheData));

        public string Serialize()
        {
            using var text = new StringWriter();
            Serializer.Serialize(text, this);
            return text.ToString();
        }

        public static PrefabCacheData Parse(string xml)
        {
            using var text = new StringReader(xml);
            return (PrefabCacheData)Serializer.Deserialize(text);
        }

        public List<Node> nodes = new List<Node>();
        public List<Surface> surfaces = new List<Surface>();

        public class Node
        {
            public string name;
            public int parent;
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 scale;
            public int mesh = -1;
            public int[] materials;
        }

        public class Surface
        {
            public string shader;
            public Color color;
            public int texture;
            public Vector2 offset;
            public Vector2 scale;
        }
    }
}
