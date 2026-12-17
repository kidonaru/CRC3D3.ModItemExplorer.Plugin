using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal static class NeiReader
    {
        public static IEnumerable<string[]> ReadRows(string path) => ReadRows(File.ReadAllBytes(path));

        public static IEnumerable<string[]> ReadRows(byte[] bytes)
        {
            using var file = WfFile.CreateFromManaged(bytes);
            using var csv = new CsvParser(file, true);
            if (!csv.isValid)
                throw new InvalidDataException("nei を開けませんでした。");

            for (int y = 1; y < csv.cellCountY; y++)
            {
                var row = new string[csv.cellCountX];
                for (int x = 0; x < row.Length; x++)
                    row[x] = Decode(csv.GetCell(x, y).ToBinary());
                yield return row;
            }
        }

        // COM3D2 の nei は CP932。CRC の Mono には日本語のコードページが入っていない。
        private static string Decode(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return string.Empty;
            var chars = new char[bytes.Length];
            var count = MultiByteToWideChar(932, 0, bytes, bytes.Length, chars, chars.Length);
            return new string(chars, 0, count);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int MultiByteToWideChar(uint codePage, uint flags, byte[] bytes, int length,
            [Out] char[] chars, int capacity);
    }
}
