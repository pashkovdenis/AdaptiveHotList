# AdaptiveHotList

High-performance self-organizing collection for .NET based on:

- `Dictionary<TKey, int>` for O(1) lookup
- contiguous `struct` array storage (better cache locality, lower GC pressure)
- index-based doubly linked list (`Prev/Next` as `int`)
- lazy weight decay (no O(n) global updates)
- local bubble-up reordering on access

> Idea: items that are accessed more often become “hot” and move closer to the front.
> Cold items gradually lose priority over time.

---

## Why this exists

Classic `LinkedList<T>`-based self-organizing collections work, but they usually suffer from:

- extra heap allocations (`LinkedListNode<T>`)
- worse CPU cache locality
- more GC pressure

`AdaptiveHotList` keeps entries in a **struct array** and reorders them using **indexes**, which makes it much more efficient for hot/cold access patterns.

This is useful for:

- adaptive caches
- hot item prioritization
- memory/context systems
- task queues with “activity weight”
- ranking based on recent usage

---

## Features

- ✅ Generic: `AdaptiveHotList<TKey, TValue>`
- ✅ O(1) lookup by key (via dictionary)
- ✅ Fast local reordering on touch/read
- ✅ Lazy decay of weights (no full scans)
- ✅ Lower allocations than `LinkedList`-based baseline
- ✅ Tests included (xUnit)
- ✅ Benchmarks included (BenchmarkDotNet)

---

## Project structure

```text
AdaptiveHotListProject/
├─ src/
│  └─ AdaptiveCollections/
│     ├─ AdaptiveHotList.cs
│     ├─ LinkedAdaptiveHotList.cs        # baseline for benchmarks
│     └─ SortedBaselineHotList.cs        # baseline for benchmarks
├─ tests/
│  └─ AdaptiveCollections.Tests/
│     └─ AdaptiveHotListTests.cs
├─ benchmarks/
│  └─ AdaptiveCollections.Benchmarks/
│     └─ HotListBenchmarks.cs
└─ AdaptiveHotListProject.sln
```

---

## How it works

Each entry stores:

- `RawWeight` — current baseline weight
- `LastTouchTick` — last operation tick when it was touched
- `Prev` / `Next` — linked order by index (not references)

### Effective weight (lazy decay)

Instead of decreasing all items every time, the effective weight is computed on demand:

```csharp
effectiveWeight = rawWeight - decayPerTick * (currentTick - lastTouchTick)
```

This means:

- hot items rise immediately
- cold items “age out” naturally
- no O(n) decay pass is needed

---

## API overview

### Main operations

- `Add(key, value)`
- `AddOrUpdate(key, value)`
- `TryGet(key, out value)` → **touches** item (increases weight + reorders)
- `TryPeek(key, out value)` → read without touching
- `Touch(key)` → manual priority boost
- `Remove(key)`
- `TopValues(count)` → returns hottest values from the head
- `TryGetAt(rank, out value)` → access by current order rank (O(n))
- `Normalize()` → re-bases weights (useful for very long-lived collections)

---

## Quick start

```csharp
using AdaptiveCollections;

var hotList = new AdaptiveHotList<string, string>(
    capacity: 128,
    accessBoost: 10.0,
    decayPerTick: 0.25,
    newItemWeight: 1.0);

// Add items
hotList.Add("a", "Alpha");
hotList.Add("b", "Beta");
hotList.Add("c", "Gamma");

// Access "b" (touches it)
if (hotList.TryGet("b", out var value))
{
    Console.WriteLine(value); // Beta
}

// "b" is now hotter and should move toward the front
foreach (var kv in hotList)
{
    Console.WriteLine($"{kv.Key} = {kv.Value}");
}

// Top hottest values
var top2 = hotList.TopValues(2);
```

---

## Performance (BenchmarkDotNet)

Benchmarks compare:

- `AdaptiveHotList` (struct-array implementation)
- `LinkedAdaptiveHotList` (Dictionary + LinkedList baseline)
- `SortedBaselineHotList` (re-sort on every touch baseline)

### Summary (your benchmark run)

> Environment note: this benchmark was run **with attached debugger**, so numbers contain extra noise.
> Run without debugger for cleaner results.

#### N = 1,000

- **TouchSkewed**
  - Adaptive: **3.048 ms**
  - LinkedList baseline: **5.165 ms**
  - SortEachTouch baseline: **473.185 ms**

- **MixedChurn**
  - Adaptive: **2.750 ms**
  - LinkedList baseline: **5.761 ms**
  - SortEachTouch baseline: **177.329 ms**

#### N = 10,000

- **TouchSkewed**
  - Adaptive: **41.248 ms**
  - LinkedList baseline: **94.365 ms**
  - SortEachTouch baseline: **6,055.300 ms**

- **MixedChurn**
  - Adaptive: **209.494 ms**
  - LinkedList baseline: **396.904 ms**
  - SortEachTouch baseline: **4,929.176 ms**

### Observations

- Adaptive struct-array version is roughly **1.7x–2.3x faster** than `LinkedList` baseline
- Allocations are significantly lower (often ~**1.7x–1.9x less**)
- Full sort on each touch is **orders of magnitude slower**

---

## Running locally

### Requirements

- .NET SDK 8+ (works on .NET 8/10)

### Build

```bash
dotnet restore
dotnet build -c Release
```

### Run tests

```bash
dotnet test tests/AdaptiveCollections.Tests/AdaptiveCollections.Tests.csproj
```

### Run benchmarks

```bash
dotnet run -c Release --project benchmarks/AdaptiveCollections.Benchmarks/AdaptiveCollections.Benchmarks.csproj
```

> For accurate benchmark results, run from terminal **without Visual Studio debugger attached**.

---

## Design notes

### Why struct-array + indexes?

Using a `struct` array gives:

- contiguous storage (better cache locality)
- fewer heap allocations
- lower GC pressure

Using `int` indexes instead of object references gives:

- cheaper node swaps
- predictable memory layout
- no `LinkedListNode<T>` allocations

---

## Complexity (practical)

- **Lookup by key**: O(1)
- **Add**: amortized O(1)
- **Remove**: O(1)
- **Touch**: O(1) average / O(k) local bubble-up (depends on how far item moves)
- **TopValues(k)**: O(k)
- **TryGetAt(rank)**: O(rank)

---

## Caveats

- This is not a sorted collection by exact weight at all times.  
  It is a **self-organizing hot list** optimized for access patterns.

- `TryGetAt(rank)` is O(n) because this structure is optimized for:
  - key lookup
  - hot/cold reordering
  - top traversal from head

- Not thread-safe by default.  
  If you need concurrency, wrap with a lock or build a striped-lock version.

---

## Roadmap ideas

- [ ] `ArrayPool<T>`-backed storage
- [ ] thread-safe variant (striped locks)
- [ ] specialized `int`/`long` key versions
- [ ] allocation-free top enumeration APIs (`Span` / buffer writer)
- [ ] BenchmarkDotNet config presets (grouped baselines, no-debug checks)

---

## License

MIT (or choose your preferred license)

---

## Author

Built with ❤️ as an experiment in fast adaptive collections for .NET.
