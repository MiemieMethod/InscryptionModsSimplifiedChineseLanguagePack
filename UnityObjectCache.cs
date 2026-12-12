using System;
using System.Collections.Generic;

namespace SimplifiedChineseLanguagePack
{
    // Unity 2019's resource scan retains native objects used as keys in a
    // ConditionalWeakTable, including the managed data of destroyed UI.Texts.
    // Values here must not reference their owner. An instance ID and a weak
    // owner allow both Unity and Mono to release retired components.
    internal sealed class UnityObjectCache<TKey, TValue> where TKey : UnityEngine.Object
    {
        private sealed class Entry
        {
            internal WeakReference<TKey> Owner;
            internal TValue Value;
        }

        private readonly Dictionary<int, Entry> entries = new();
        private readonly List<int> expired = new();
        private int additions;

        internal TValue GetValue(TKey key, Func<TKey, TValue> create)
        {
            if (TryGetValue(key, out TValue value)) return value;
            if (key == null) throw new ArgumentNullException(nameof(key));
            // Bound stale values even in a long scene that creates many texts.
            // Cache hits never walk the table.
            if (++additions >= 64) RemoveDestroyed();
            value = create(key);
            entries[key.GetInstanceID()] = new Entry { Owner = new WeakReference<TKey>(key), Value = value };
            return value;
        }

        internal bool TryGetValue(TKey key, out TValue value)
        {
            value = default;
            if (key == null) return false;
            int id = key.GetInstanceID();
            if (!entries.TryGetValue(id, out Entry entry)) return false;
            if (entry.Owner.TryGetTarget(out TKey owner) && owner != null && owner == key)
            {
                value = entry.Value;
                return true;
            }
            // Unity can reuse an instance ID after destroying its old owner.
            entries.Remove(id);
            return false;
        }

        internal void Remove(TKey key)
        {
            if (key != null) entries.Remove(key.GetInstanceID());
        }

        internal void RemoveDestroyed()
        {
            additions = 0;
            foreach (var pair in entries)
                if (!pair.Value.Owner.TryGetTarget(out TKey owner) || owner == null) expired.Add(pair.Key);
            foreach (int id in expired) entries.Remove(id);
            expired.Clear();
        }
    }
}
