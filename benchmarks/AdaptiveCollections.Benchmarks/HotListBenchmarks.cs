#nullable enable
using System;
using AdaptiveCollections;
using BenchmarkDotNet.Attributes;

namespace AdaptiveCollections.Benchmarks;

[MemoryDiagnoser]
[SimpleJob]
public class HotListBenchmarks
{
    private int[] _touchSequence = Array.Empty<int>();
    private int[] _opCodes = Array.Empty<int>();
    private int[] _opKeys = Array.Empty<int>();

    [Params(1_000, 10_000)]
    public int N;

    [Params(20_000)]
    public int Operations;

    [Params(64)]
    public int HotSet;

    [GlobalSetup]
    public void GlobalSetup()
    {
        var rng = new Random(42);

        _touchSequence = new int[Operations];
        for (int i = 0; i < _touchSequence.Length; i++)
        {
            bool hot = rng.NextDouble() < 0.90;
            _touchSequence[i] = hot
                ? rng.Next(0, Math.Min(HotSet, N))
                : rng.Next(0, N);
        }

        _opCodes = new int[Operations];
        _opKeys = new int[Operations];
        for (int i = 0; i < Operations; i++)
        {
            // 0=TryGet, 1=Touch, 2=Remove+Add
            int dice = rng.Next(100);
            _opCodes[i] = dice switch
            {
                < 55 => 0,
                < 90 => 1,
                _ => 2
            };
            _opKeys[i] = rng.Next(0, N);
        }
    }

    [Benchmark(Baseline = true)]
    public int Adaptive_StructArray_TouchSkewed()
    {
        var list = new AdaptiveHotList<int, int>(capacity: N, accessBoost: 3.5, decayPerTick: 0.10);
        Populate(list);
        return RunTouchWorkload(list);
    }

    [Benchmark]
    public int Baseline_LinkedList_TouchSkewed()
    {
        var list = new LinkedAdaptiveHotList<int, int>(capacity: N, accessBoost: 3.5, decayPerTick: 0.10);
        Populate(list);
        return RunTouchWorkload(list);
    }

    [Benchmark]
    public int Baseline_SortEachTouch_TouchSkewed()
    {
        var list = new SortedBaselineHotList<int, int>(capacity: N, accessBoost: 3.5, decayPerTick: 0.10);
        Populate(list);
        return RunTouchWorkload(list);
    }

    [Benchmark]
    public int Adaptive_StructArray_MixedChurn()
    {
        var list = new AdaptiveHotList<int, int>(capacity: N, accessBoost: 4.0, decayPerTick: 0.15);
        Populate(list);
        return RunMixedChurn(list);
    }

    [Benchmark]
    public int Baseline_LinkedList_MixedChurn()
    {
        var list = new LinkedAdaptiveHotList<int, int>(capacity: N, accessBoost: 4.0, decayPerTick: 0.15);
        Populate(list);
        return RunMixedChurn(list);
    }

    [Benchmark]
    public int Baseline_SortEachTouch_MixedChurn()
    {
        var list = new SortedBaselineHotList<int, int>(capacity: N, accessBoost: 4.0, decayPerTick: 0.15);
        Populate(list);
        return RunMixedChurn(list);
    }

    private void Populate(IAdaptiveHotCollection<int, int> list)
    {
        for (int i = 0; i < N; i++)
            list.Add(i, i);
    }

    private int RunTouchWorkload(IAdaptiveHotCollection<int, int> list)
    {
        int checksum = 0;
        for (int i = 0; i < _touchSequence.Length; i++)
        {
            int key = _touchSequence[i];
            if (list.TryGet(key, out var value))
                checksum += value;
        }

        // read top few to anchor output and avoid dead-code elimination
        var top = list.TopValues(8);
        for (int i = 0; i < top.Count; i++)
            checksum ^= top[i];
        return checksum;
    }

    private int RunMixedChurn(IAdaptiveHotCollection<int, int> list)
    {
        int checksum = 0;
        int nextDynamicKey = N;

        for (int i = 0; i < Operations; i++)
        {
            int op = _opCodes[i];
            int key = _opKeys[i];

            switch (op)
            {
                case 0:
                    if (list.TryGet(key, out int value))
                        checksum += value;
                    break;

                case 1:
                    if (list.Touch(key))
                        checksum++;
                    break;

                default:
                    // remove some existing key, then add a new one to keep count roughly stable
                    if (list.Remove(key))
                    {
                        checksum ^= key;
                        list.Add(nextDynamicKey, nextDynamicKey);
                        nextDynamicKey++;
                    }
                    break;
            }
        }

        return checksum ^ list.Count;
    }
}
