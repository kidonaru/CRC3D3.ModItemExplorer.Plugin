using System.Collections.Generic;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// 作り直したものを、作り直す前のものから引く表。作り直しが重なっても最初のものから最新のものを引ける
    /// </summary>
    public class ReplacementTable<T> where T : class
    {
        private readonly Dictionary<T, T> _next = new Dictionary<T, T>();

        public void Replace(T old, T replacement)
        {
            if (old != null && replacement != null && !ReferenceEquals(old, replacement))
            {
                _next[old] = replacement;
            }
        }

        /// <summary>item を作り直した最新のもの。作り直していなければ item</summary>
        public T Resolve(T item)
        {
            T next;
            while (item != null && _next.TryGetValue(item, out next))
            {
                item = next;
            }
            return item;
        }

        public void Clear()
        {
            _next.Clear();
        }
    }
}
