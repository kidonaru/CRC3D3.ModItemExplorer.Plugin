using System;
using System.Text;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>形式の不正。パーサーの入口で捕まえて ParseResult の失敗に変える</summary>
    internal sealed class ParseException : Exception
    {
        public ParseException(string message) : base(message) { }
    }

    /// <summary>BinaryReader (UTF-8) と同じ解釈で読み、ファイル長を超える読み込みを ParseException にする</summary>
    internal sealed class BinReader
    {
        private readonly byte[] _data;

        public int Position { get; private set; }
        public int Remaining => _data.Length - Position;

        public BinReader(byte[] data)
        {
            _data = data;
        }

        public static ParseResult<T> Run<T>(byte[] data, Func<BinReader, T> read, byte[] terminator)
        {
            if (data == null)
                return ParseResult<T>.Failure("データがありません");
            var reader = new BinReader(data);
            try
            {
                var value = read(reader);
                return ParseResult<T>.Success(value, data, reader.Position, terminator);
            }
            catch (ParseException e)
            {
                return ParseResult<T>.Failure(e.Message);
            }
        }

        public void ExpectHeader(string header)
        {
            var actual = ReadString();
            if (actual != header)
                throw new ParseException($"ヘッダーが {header} ではありません: {(IsPrintableHeader(actual) ? actual : "別の形式のファイル")}");
        }

        private static bool IsPrintableHeader(string s)
        {
            if (s.Length > 32)
                return false;
            foreach (var c in s)
            {
                if (c < 0x20 || c >= 0x7F)
                    return false;
            }
            return true;
        }

        public byte ReadByte()
        {
            Require(1);
            return _data[Position++];
        }

        public bool ReadBoolean() => ReadByte() != 0;

        public ushort ReadUInt16()
        {
            Require(2);
            var v = BitConverter.ToUInt16(_data, Position);
            Position += 2;
            return v;
        }

        public int ReadInt32()
        {
            Require(4);
            var v = BitConverter.ToInt32(_data, Position);
            Position += 4;
            return v;
        }

        public float ReadSingle()
        {
            Require(4);
            var v = BitConverter.ToSingle(_data, Position);
            Position += 4;
            return v;
        }

        public string ReadString()
        {
            var length = Read7BitEncodedInt();
            if (length < 0)
                throw new ParseException($"文字列の長さが不正です: {length}");
            Require(length);
            var s = Encoding.UTF8.GetString(_data, Position, length);
            Position += length;
            return s;
        }

        public byte[] ReadBytes(int count)
        {
            RequireCount(count, 1);
            var bytes = new byte[count];
            Buffer.BlockCopy(_data, Position, bytes, 0, count);
            Position += count;
            return bytes;
        }

        public void Skip(int count)
        {
            RequireCount(count, 1);
            Position += count;
        }

        /// <summary>要素が count 個並ぶだけの残りがあるかを、配列を確保する前に確かめる</summary>
        public int ReadCount(int minElementSize)
        {
            var count = ReadInt32();
            RequireCount(count, minElementSize);
            return count;
        }

        /// <summary>ゲームが for の上限にだけ使う数。負の数は 0 回として扱う</summary>
        public int ReadLoopCount(int minElementSize)
        {
            var count = ReadInt32();
            if (count <= 0)
                return 0;
            RequireCount(count, minElementSize);
            return count;
        }

        public void RequireCount(int count, int minElementSize)
        {
            if (count < 0 || (long)count * minElementSize > Remaining)
                throw new ParseException($"要素数 {count} がファイルの残り {Remaining} バイトに収まりません (位置 {Position})");
        }

        private int Read7BitEncodedInt()
        {
            var result = 0;
            for (var shift = 0; shift < 35; shift += 7)
            {
                var b = ReadByte();
                result |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                    return result;
            }
            throw new ParseException($"文字列の長さの符号化が不正です (位置 {Position})");
        }

        private void Require(int count)
        {
            if (count > Remaining)
                throw new ParseException($"ファイルの終端を越えて読もうとしました (位置 {Position}、必要 {count} バイト、残り {Remaining} バイト)");
        }
    }
}
