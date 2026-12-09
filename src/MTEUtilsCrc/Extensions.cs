using System;
using System.Collections.Generic;

namespace COM3D2.MotionTimelineEditor
{
    public static partial class Extensions
    {
        public static TValue GetOrCreate<TKey, TValue>(this Dictionary<TKey, TValue> self, TKey key)
            where TValue : new()
        {
            TValue value;
            if (!self.TryGetValue(key, out value))
            {
                value = new TValue();
                self[key] = value;
            }

            return value;
        }

        public static TValue GetOrCreate<TKey, TValue>(
            this Dictionary<TKey, TValue> self,
            TKey key,
            Func<TValue> create)
        {
            TValue value;
            if (!self.TryGetValue(key, out value))
            {
                value = create();
                self[key] = value;
            }

            return value;
        }

        public static TValue GetOrDefault<TKey, TValue>(
            this Dictionary<TKey, TValue> self,
            TKey key)
        {
            if (key == null)
            {
                return default(TValue);
            }

            TValue value;
            if (!self.TryGetValue(key, out value))
            {
                return default(TValue);
            }

            return value;
        }

        public static TValue GetOrDefault<TKey, TValue>(
            this Dictionary<TKey, TValue> self,
            TKey key,
            TValue defaultValue)
        {
            if (key == null)
            {
                return defaultValue;
            }

            TValue value;
            if (!self.TryGetValue(key, out value))
            {
                return defaultValue;
            }

            return value;
        }

        public static T GetOrDefault<T>(this List<T> list, int index, T defaultValue)
        {
            if (index >= 0 && index < list.Count)
            {
                return list[index];
            }
            return defaultValue;
        }

        public static T GetOrDefault<T>(this List<T> list, int index)
            where T : class
        {
            if (index >= 0 && index < list.Count)
            {
                return list[index];
            }
            return null;
        }

        public static T GetOrDefault<T>(this T[] array, int index)
            where T : class
        {
            if (index >= 0 && index < array.Length)
            {
                return array[index];
            }
            return null;
        }

        public static T GetOrDefault<T>(this T[] array, int index, T defaultValue)
        {
            if (index >= 0 && index < array.Length)
            {
                return array[index];
            }
            return defaultValue;
        }
    }
}
