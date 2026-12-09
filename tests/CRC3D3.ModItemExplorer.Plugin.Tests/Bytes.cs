using System;
using System.IO;
using System.Text;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    /// <summary>ゲームのファイルを書いたツールと同じく BinaryWriter (UTF-8) でバイト列を作る</summary>
    internal static class Bytes
    {
        public static byte[] Build(Action<BinaryWriter> write)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
                write(w);
            return ms.ToArray();
        }

        public static byte[] Concat(byte[] a, byte[] b)
        {
            var result = new byte[a.Length + b.Length];
            a.CopyTo(result, 0);
            b.CopyTo(result, a.Length);
            return result;
        }

        public static byte[] Truncate(byte[] data, int removeBytes) => data.AsSpan(0, data.Length - removeBytes).ToArray();

        public static void WriteFloats(this BinaryWriter w, params float[] values)
        {
            foreach (var v in values)
                w.Write(v);
        }
    }
}
