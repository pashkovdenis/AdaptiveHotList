#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;

namespace AdaptiveCollections;

/// <summary>
/// Baseline implementation using Dictionary + LinkedList (more allocations, poorer locality).
/// Useful for benchmarking against the struct-array version.
/// </summary>
public sealed class LinkedAdaptiveHotList<TKey, TValue> : IAdaptiveHotCollection<TKey, TValue>
    where TKey : notnull
{
    private sealed class NodePayload
    {
        public required TKey Key;
        public required TValue Value;
        public double RawWeight;
        public long LastTouchTick;
    }

    private readonly Dictionary<TKey, LinkedListNode<NodePayload>> _map;
    private readonly LinkedList<NodePayload> _list = new();

    private long _tick;
    private readonly double _accessBoost;
    private readonly double _decayPerTick;
    private readonly double _newItemWeight;

    public LinkedAdaptiveHotList(
        int capacity = 16,
        double accessBoost = 10.0,
        double decayPerTick = 0.25,
        double newItemWeight = 1.0,
        IEqualityComparer<TKey>? comparer = null)
    {
        _map = new Dictionary<TKey, LinkedListNode<NodePayload>>(Math.Max(1, capacity), comparer);
        _accessBoost = accessBoost;
        _decayPerTick = decayPerTick;
        _newItemWeight = newItemWeight;
    }

    public int Count => _map.Count;

    public bool ContainsKey(TKey key) => _map.ContainsKey(key);

    public void Add(TKey key, TValue value)
    {
        if (_map.ContainsKey(key))
            throw new ArgumentException($"Key already exists: {key}", nameof(key));

        _tick++;
        var payload = new NodePayload
        {
            Key = key,
            Value = value,
            RawWeight = _newItemWeight,
            LastTouchTick = _tick
        };

        var node = _list.AddLast(payload);
        _map.Add(key, node);
    }

    public void AddOrUpdate(TKey key, TValue value)
    {
        if (_map.TryGetValue(key, out var node))
        {
            node.Value.Value = value;
            TouchNode(node);
            return;
        }

        Add(key, value);
    }

    public bool TryGet(TKey key, out TValue value)
    {
        if (!_map.TryGetValue(key, out var node))
        {
            value = default!;
            return false;
        }

        value = node.Value.Value;
        TouchNode(node);
        return true;
    }

    public bool TryPeek(TKey key, out TValue value)
    {
        if (_map.TryGetValue(key, out var node))
        {
            value = node.Value.Value;
            return true;
        }

        value = default!;
        return false;
    }

    public bool Touch(TKey key)
    {
        if (!_map.TryGetValue(key, out var node))
            return false;

        TouchNode(node);
        return true;
    }

    public bool Remove(TKey key)
    {
        if (!_map.TryGetValue(key, out var node))
            return false;

        _list.Remove(node);
        _map.Remove(key);
        return true;
    }

    public void Clear()
    {
        _list.Clear();
        _map.Clear();
        _tick = 0;
    }

    public IReadOnlyList<TValue> TopValues(int count)
    {
        if (count <= 0 || _map.Count == 0)
            return Array.Empty<TValue>();

        var result = new List<TValue>(Math.Min(count, _map.Count));
        var cur = _list.First;
        while (cur is not null && result.Count < count)
        {
            result.Add(cur.Value.Value);
            cur = cur.Next;
        }

        return result;
    }

    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator()
    {
        var cur = _list.First;
        while (cur is not null)
        {
            yield return new KeyValuePair<TKey, TValue>(cur.Value.Key, cur.Value.Value);
            cur = cur.Next;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private void TouchNode(LinkedListNode<NodePayload> node)
    {
        _tick++;
        var p = node.Value;
        p.RawWeight = EffectiveWeight(p, _tick) + _accessBoost;
        p.LastTouchTick = _tick;

        while (node.Previous is { } prev)
        {
            if (EffectiveWeight(p, _tick) <= EffectiveWeight(prev.Value, _tick))
                break;

            _list.Remove(node);
            _list.AddBefore(prev, node);
        }
    }

    private double EffectiveWeight(NodePayload p, long currentTick)
    {
        long age = currentTick - p.LastTouchTick;
        return p.RawWeight - (age * _decayPerTick);
    }
}
