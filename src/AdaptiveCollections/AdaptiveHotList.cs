#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AdaptiveCollections;

/// <summary>
/// High-performance self-organizing list with:
/// - O(1) key lookup (Dictionary)
/// - contiguous struct storage (array of entries)
/// - doubly linked order via integer indices
/// - lazy weight decay (no O(n) global decay pass)
/// </summary>
public sealed class AdaptiveHotList<TKey, TValue> : IAdaptiveHotCollection<TKey, TValue>
    where TKey : notnull
{
    private const int None = -1;

    private struct Entry
    {
        public bool Used;
        public TKey Key;
        public TValue Value;

        public double RawWeight;
        public long LastTouchTick;

        public int Prev;
        public int Next;
        public int NextFree;
    }

    private readonly Dictionary<TKey, int> _indexByKey;
    private Entry[] _entries;

    private int _head = None;
    private int _tail = None;

    private int _count;
    private int _nextUnused;
    private int _freeHead = None;

    private long _tick;

    private readonly double _accessBoost;
    private readonly double _decayPerTick;
    private readonly double _newItemWeight;

    public AdaptiveHotList(
        int capacity = 16,
        double accessBoost = 10.0,
        double decayPerTick = 0.25,
        double newItemWeight = 1.0,
        IEqualityComparer<TKey>? comparer = null)
    {
        if (capacity < 1) capacity = 1;
        if (!double.IsFinite(accessBoost)) throw new ArgumentOutOfRangeException(nameof(accessBoost));
        if (!double.IsFinite(decayPerTick) || decayPerTick < 0) throw new ArgumentOutOfRangeException(nameof(decayPerTick));
        if (!double.IsFinite(newItemWeight)) throw new ArgumentOutOfRangeException(nameof(newItemWeight));

        _entries = new Entry[capacity];
        _indexByKey = new Dictionary<TKey, int>(capacity, comparer);

        _accessBoost = accessBoost;
        _decayPerTick = decayPerTick;
        _newItemWeight = newItemWeight;
    }

    public int Count => _count;
    public int Capacity => _entries.Length;
    public long Tick => _tick;

    public bool ContainsKey(TKey key)
    {
        ref int idxRef = ref CollectionsMarshal.GetValueRefOrNullRef(_indexByKey, key);
        return !Unsafe.IsNullRef(ref idxRef);
    }

    public void Add(TKey key, TValue value)
    {
        _tick++;

        ref int idxRef = ref CollectionsMarshal.GetValueRefOrAddDefault(_indexByKey, key, out bool exists);
        if (exists)
            throw new ArgumentException($"Key already exists: {key}", nameof(key));

        int idx = AllocateSlot();
        idxRef = idx;

        ref Entry entry = ref _entries[idx];
        entry.Used = true;
        entry.Key = key;
        entry.Value = value;
        entry.RawWeight = _newItemWeight;
        entry.LastTouchTick = _tick;
        entry.Prev = None;
        entry.Next = None;
        entry.NextFree = None;

        AppendToTail(idx);
        _count++;
    }

    public void AddOrUpdate(TKey key, TValue value)
    {
        ref int idxRef = ref CollectionsMarshal.GetValueRefOrNullRef(_indexByKey, key);
        if (!Unsafe.IsNullRef(ref idxRef))
        {
            _entries[idxRef].Value = value;
            TouchByIndex(idxRef);
            return;
        }

        Add(key, value);
    }

    public bool TryGet(TKey key, out TValue value)
    {
        ref int idxRef = ref CollectionsMarshal.GetValueRefOrNullRef(_indexByKey, key);
        if (Unsafe.IsNullRef(ref idxRef))
        {
            value = default!;
            return false;
        }

        int idx = idxRef;
        value = _entries[idx].Value;
        TouchByIndex(idx);
        return true;
    }

    public bool TryPeek(TKey key, out TValue value)
    {
        ref int idxRef = ref CollectionsMarshal.GetValueRefOrNullRef(_indexByKey, key);
        if (Unsafe.IsNullRef(ref idxRef))
        {
            value = default!;
            return false;
        }

        value = _entries[idxRef].Value;
        return true;
    }

    public bool Touch(TKey key)
    {
        ref int idxRef = ref CollectionsMarshal.GetValueRefOrNullRef(_indexByKey, key);
        if (Unsafe.IsNullRef(ref idxRef))
            return false;

        TouchByIndex(idxRef);
        return true;
    }

    /// <summary>
    /// O(rank) access in current hot-order (0 = hottest). Also heats the element.
    /// </summary>
    public bool TryGetAt(int rank, out TValue value)
    {
        if ((uint)rank >= (uint)_count)
        {
            value = default!;
            return false;
        }

        int idx = _head;
        for (int i = 0; i < rank; i++)
        {
            idx = _entries[idx].Next;
        }

        value = _entries[idx].Value;
        TouchByIndex(idx);
        return true;
    }

    public bool TryGetEffectiveWeight(TKey key, out double weight)
    {
        ref int idxRef = ref CollectionsMarshal.GetValueRefOrNullRef(_indexByKey, key);
        if (Unsafe.IsNullRef(ref idxRef))
        {
            weight = default;
            return false;
        }

        ref Entry e = ref _entries[idxRef];
        weight = EffectiveWeight(ref e, _tick);
        return true;
    }

    public bool Remove(TKey key)
    {
        ref int idxRef = ref CollectionsMarshal.GetValueRefOrNullRef(_indexByKey, key);
        if (Unsafe.IsNullRef(ref idxRef))
            return false;

        int idx = idxRef;
        Detach(idx);
        _indexByKey.Remove(key);

        // return slot to free-list
        _entries[idx] = default;
        _entries[idx].NextFree = _freeHead;
        _freeHead = idx;

        _count--;
        return true;
    }

    public void Clear()
    {
        Array.Clear(_entries, 0, _entries.Length);
        _indexByKey.Clear();
        _head = None;
        _tail = None;
        _count = 0;
        _nextUnused = 0;
        _freeHead = None;
        _tick = 0;
    }

    public IReadOnlyList<TValue> TopValues(int count)
    {
        if (count <= 0 || _count == 0)
            return Array.Empty<TValue>();

        var result = new List<TValue>(Math.Min(count, _count));
        int idx = _head;
        while (idx != None && result.Count < count)
        {
            result.Add(_entries[idx].Value);
            idx = _entries[idx].Next;
        }

        return result;
    }

    public IReadOnlyList<KeyValuePair<TKey, TValue>> TopEntries(int count)
    {
        if (count <= 0 || _count == 0)
            return Array.Empty<KeyValuePair<TKey, TValue>>();

        var result = new List<KeyValuePair<TKey, TValue>>(Math.Min(count, _count));
        int idx = _head;
        while (idx != None && result.Count < count)
        {
            ref readonly Entry e = ref _entries[idx];
            result.Add(new KeyValuePair<TKey, TValue>(e.Key, e.Value));
            idx = e.Next;
        }

        return result;
    }

    /// <summary>
    /// Re-bases all raw weights to current tick (useful in long-living instances).
    /// </summary>
    public void Normalize()
    {
        if (_count == 0)
            return;

        int idx = _head;
        while (idx != None)
        {
            ref Entry e = ref _entries[idx];
            e.RawWeight = EffectiveWeight(ref e, _tick);
            e.LastTouchTick = _tick;
            idx = e.Next;
        }
    }

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator()
    {
        int idx = _head;
        while (idx != None)
        {
            var e = _entries[idx]; // copy is required inside iterator blocks
            yield return new KeyValuePair<TKey, TValue>(e.Key, e.Value);
            idx = e.Next;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<KeyValuePair<TKey, TValue>>)this).GetEnumerator();

    public struct Enumerator
    {
        private readonly AdaptiveHotList<TKey, TValue> _owner;
        private int _next;
        private KeyValuePair<TKey, TValue> _current;

        internal Enumerator(AdaptiveHotList<TKey, TValue> owner)
        {
            _owner = owner;
            _next = owner._head;
            _current = default;
        }

        public KeyValuePair<TKey, TValue> Current => _current;

        public bool MoveNext()
        {
            if (_next == None)
                return false;

            ref readonly Entry e = ref _owner._entries[_next];
            _current = new KeyValuePair<TKey, TValue>(e.Key, e.Value);
            _next = e.Next;
            return true;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int AllocateSlot()
    {
        if (_freeHead != None)
        {
            int idx = _freeHead;
            _freeHead = _entries[idx].NextFree;
            return idx;
        }

        if (_nextUnused == _entries.Length)
            Grow();

        return _nextUnused++;
    }

    private void Grow()
    {
        int current = _entries.Length;
        int newSize = current < 1024 ? current * 2 : current + (current >> 1);
        Array.Resize(ref _entries, newSize);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void AppendToTail(int idx)
    {
        if (_tail == None)
        {
            _head = _tail = idx;
            _entries[idx].Prev = None;
            _entries[idx].Next = None;
            return;
        }

        _entries[idx].Prev = _tail;
        _entries[idx].Next = None;
        _entries[_tail].Next = idx;
        _tail = idx;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Detach(int idx)
    {
        int prev = _entries[idx].Prev;
        int next = _entries[idx].Next;

        if (prev != None) _entries[prev].Next = next;
        else _head = next;

        if (next != None) _entries[next].Prev = prev;
        else _tail = prev;

        _entries[idx].Prev = None;
        _entries[idx].Next = None;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void TouchByIndex(int idx)
    {
        _tick++;

        ref Entry e = ref _entries[idx];
        double current = EffectiveWeight(ref e, _tick);
        e.RawWeight = current + _accessBoost;
        e.LastTouchTick = _tick;

        BubbleUp(idx);
    }

    private void BubbleUp(int idx)
    {
        // local bubbling toward head only; hot items rise quickly
        while (true)
        {
            int prev = _entries[idx].Prev;
            if (prev == None)
                return;

            ref Entry current = ref _entries[idx];
            ref Entry previous = ref _entries[prev];

            double wCur = EffectiveWeight(ref current, _tick);
            double wPrev = EffectiveWeight(ref previous, _tick);
            if (wCur <= wPrev)
                return;

            SwapWithPrev(idx, prev);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SwapWithPrev(int idx, int prev)
    {
        int prevPrev = _entries[prev].Prev;
        int next = _entries[idx].Next;

        // prevPrev -> idx
        if (prevPrev != None) _entries[prevPrev].Next = idx;
        else _head = idx;

        _entries[idx].Prev = prevPrev;
        _entries[idx].Next = prev;

        // idx -> prev
        _entries[prev].Prev = idx;
        _entries[prev].Next = next;

        // prev -> next
        if (next != None) _entries[next].Prev = prev;
        else _tail = prev;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private double EffectiveWeight(ref Entry e, long currentTick)
    {
        long age = currentTick - e.LastTouchTick;
        return e.RawWeight - (age * _decayPerTick);
    }
}
