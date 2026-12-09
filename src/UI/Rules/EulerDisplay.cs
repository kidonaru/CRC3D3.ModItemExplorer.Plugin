using System;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// 回転の欄に出すオイラー角を覚える。四元数からオイラー角へ戻すと別の表し方 ((100, 30, 0) が (80, 210, 180) など) になるので、
    /// 欄で入れた値から作った四元数がそのまま残っている間は、入れた値を出し続ける
    /// </summary>
    public sealed class EulerDisplay
    {
        private int _id;
        private Quaternion _rotation;
        private Vector3 _euler;

        /// <summary>id の配置の回転が、最後に覚えた四元数とビット単位で同じなら、そのときのオイラー角を返す</summary>
        public bool TryGet(int id, Quaternion rotation, out Vector3 euler)
        {
            euler = _euler;
            return id != 0 && id == _id && SameBits(rotation, _rotation);
        }

        public void Remember(int id, Quaternion rotation, Vector3 euler)
        {
            _id = id;
            _rotation = rotation;
            _euler = euler;
        }

        private static bool SameBits(Quaternion a, Quaternion b)
        {
            return Bits(a.x) == Bits(b.x) && Bits(a.y) == Bits(b.y) && Bits(a.z) == Bits(b.z) && Bits(a.w) == Bits(b.w);
        }

        private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);
    }
}
