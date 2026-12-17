using System;
using System.IO;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal sealed class ComResourceMesh
    {
        public Vector3[] vertices, normals;
        public Vector2[] uv;
        public int[][] triangles;

        public static ComResourceMesh Read(BinaryReader reader)
        {
            var name = reader.AlignedString();
            var stream = reader.BaseStream;
            var counts = new int[reader.Count(48)];
            long indexBytes = 0;
            for (var i = 0; i < counts.Length; i++)
            {
                var start = reader.ReadUInt32();
                var count = reader.ReadInt32();
                var topology = reader.ReadInt32();
                var baseVertex = reader.ReadUInt32();
                if (start != indexBytes || count < 0 || count % 3 != 0 || topology != 0 || baseVertex != 0)
                    throw new InvalidDataException($"未対応のサブメッシュです。{name}");
                counts[i] = count;
                indexBytes += count * 2L;
                stream.Position += 32;
            }

            // 静的メッシュではブレンドシェイプとボーンの配列長、ルートボーンのハッシュはすべて 0。
            for (var i = 0; i < 9; i++)
                if (reader.ReadInt32() != 0) throw new InvalidDataException($"変形を伴うメッシュです。{name}");

            var compression = reader.ReadByte();
            reader.Align4();
            var indexFormat = reader.ReadInt32();
            if (compression != 0 || indexFormat != 0 || reader.Count(1) != indexBytes)
                throw new InvalidDataException($"未対応のメッシュ形式です。{name}");
            var indices = stream.Position;
            stream.Position += indexBytes;
            reader.Align4();

            var vertexCount = reader.Count(20);
            var channelCount = reader.Count(4);
            if (vertexCount == 0 || channelCount < 5) throw new InvalidDataException($"頂点データが不足しています。{name}");

            (byte stream, byte offset, byte format, byte dimension) Channel() =>
                (reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());

            var position = Channel();
            var normal = Channel();
            Channel(); // 接線
            Channel(); // 頂点色
            var texCoord = Channel();
            stream.Position += (channelCount - 5) * 4;
            var dataSize = reader.Count(1);
            var data = stream.Position;
            var stride = dataSize / vertexCount;
            var hasNormals = normal.dimension != 0;
            if (position != (0, 0, 0, 3) || hasNormals && normal != (0, 12, 0, 3) ||
                texCoord.stream != 0 || texCoord.format != 0 || texCoord.dimension != 2 ||
                dataSize % vertexCount != 0 || texCoord.offset < (hasNormals ? 24 : 12) || texCoord.offset + 8 > stride)
                throw new InvalidDataException($"未対応の頂点配置です。{name}");

            var mesh = new ComResourceMesh
            {
                vertices = new Vector3[vertexCount],
                normals = hasNormals ? new Vector3[vertexCount] : Array.Empty<Vector3>(),
                uv = new Vector2[vertexCount],
                triangles = new int[counts.Length][],
            };
            stream.Position = indices;
            for (var i = 0; i < counts.Length; i++)
            {
                var part = new int[counts[i]];
                for (var j = 0; j < part.Length; j++)
                {
                    var index = reader.ReadUInt16();
                    if (index >= vertexCount) throw new InvalidDataException($"頂点番号が範囲外です。{name}");
                    part[j] = index;
                }
                mesh.triangles[i] = part;
            }

            Vector3 ReadVector() => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (var i = 0; i < vertexCount; i++)
            {
                var start = data + i * stride;
                stream.Position = start;
                mesh.vertices[i] = ReadVector();
                if (hasNormals) mesh.normals[i] = ReadVector();
                stream.Position = start + texCoord.offset;
                mesh.uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }
            return mesh;
        }
    }
}
