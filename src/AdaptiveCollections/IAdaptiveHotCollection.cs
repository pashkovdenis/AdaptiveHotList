#nullable enable
using System.Collections.Generic;

namespace AdaptiveCollections;

public interface IAdaptiveHotCollection<TKey, TValue> : IEnumerable<KeyValuePair<TKey, TValue>>
    where TKey : notnull
{
    int Count { get; }
    bool ContainsKey(TKey key);

    void Add(TKey key, TValue value);
    void AddOrUpdate(TKey key, TValue value);

    bool TryGet(TKey key, out TValue value);
    bool TryPeek(TKey key, out TValue value);
    bool Touch(TKey key);
    bool Remove(TKey key);

    void Clear();
    IReadOnlyList<TValue> TopValues(int count);
}
