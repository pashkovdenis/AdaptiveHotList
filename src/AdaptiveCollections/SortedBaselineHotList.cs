#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;

namespace AdaptiveCollections;

/// <summary>
/// Slow baseline: keeps an array list and re-sorts after each touch.
/// Included for benchmark contrast.
/// </summary>
public sealed class SortedBaselineHotList<TKey, TValue> : IAdaptiveHotCollection<TKey, TValue>
    where TKey : notnull
{
    private sealed class Item
    {
        public required TKey Key;
        public required TValue Value;
        public double RawWeight;
        public long LastTouchTick;
    }

    private readonly Dictionary<TKey, Item> _map;
    private readonly List<Item> _items;

    private long _tick;
    private readonly double _accessBoost;
    private readonly double _decayPerTick;
    private readonly double _newItemWeight;

    public SortedBaselineHotList(
        int capacity = 16,
        double accessBoost = 10.0,
        double decayPerTick = 0.25,
        double newItemWeight = 1.0,
        IEqualityComparer<TKey>? comparer = null)
    {
        _map = new Dictionary<TKey, Item>(Math.Max(1, capacity), comparer);
        _items = new List<Item>(Math.Max(1, capacity));
        _accessBoost = accessBoost;
        _decayPerTick = decayPerTick;
        _newItemWeight = newItemWeight;
    }

    public int Count => _items.Count;

    public bool ContainsKey(TKey key) => _map.ContainsKey(key);

    public void Add(TKey key, TValue value)
    {
        if (_map.ContainsKey(key))
            throw new ArgumentException($"Key already exists: {key}", nameof(key));

        _tick++;
        var item = new Item
        {
            Key = key,
            Value = value,
            RawWeight = _newItemWeight,
            LastTouchTick = _tick
        };

        _map.Add(key, item);
        _items.Add(item);
    }

    public void AddOrUpdate(TKey key, TValue value)
    {
        if (_map.TryGetValue(key, out var item))
        {
            item.Value = value;
            TouchItem(item);
            return;
        }

        Add(key, value);
    }

    public bool TryGet(TKey key, out TValue value)
    {
        if (!_map.TryGetValue(key, out var item))
        {
            value = default!;
            return false;
        }

        value = item.Value;
        TouchItem(item);
        return true;
    }

    public bool TryPeek(TKey key, out TValue value)
    {
        if (_map.TryGetValue(key, out var item))
        {
            value = item.Value;
            return true;
        }

        value = default!;
        return false;
    }

    public bool Touch(TKey key)
    {
        if (!_map.TryGetValue(key, out var item))
            return false;

        TouchItem(item);
        return true;
    }

    public bool Remove(TKey key)
    {
        if (!_map.TryGetValue(key, out var item))
            return false;

        _map.Remove(key);
        _items.Remove(item);
        return true;
    }

    public void Clear()
    {
        _map.Clear();
        _items.Clear();
        _tick = 0;
    }

    public IReadOnlyList<TValue> TopValues(int count)
    {
        if (count <= 0 || _items.Count == 0)
            return Array.Empty<TValue>();

        EnsureSorted();

        int take = Math.Min(count, _items.Count);
        var result = new List<TValue>(take);
        for (int i = 0; i < take; i++)
            result.Add(_items[i].Value);
        return result;
    }

    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator()
    {
        EnsureSorted();
        foreach (var item in _items)
            yield return new KeyValuePair<TKey, TValue>(item.Key, item.Value);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private void TouchItem(Item item)
    {
        _tick++;
        item.RawWeight = EffectiveWeight(item, _tick) + _accessBoost;
        item.LastTouchTick = _tick;
        EnsureSorted();
    }

    private void EnsureSorted()
    {
        _items.Sort((a, b) => EffectiveWeight(b, _tick).CompareTo(EffectiveWeight(a, _tick)));
    }

    private double EffectiveWeight(Item item, long currentTick)
    {
        long age = currentTick - item.LastTouchTick;
        return item.RawWeight - (age * _decayPerTick);
    }
}
