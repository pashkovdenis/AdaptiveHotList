```

BenchmarkDotNet v0.13.12, Windows 11 (10.0.26200.7840)
Unknown processor
.NET SDK 10.0.101
  [Host]     : .NET 8.0.22 (8.0.2225.52707), X64 RyuJIT AVX-512F+CD+BW+DQ+VL+VBMI [AttachedDebugger]
  DefaultJob : .NET 8.0.22 (8.0.2225.52707), X64 RyuJIT AVX-512F+CD+BW+DQ+VL+VBMI


```
| Method                             | N     | Operations | HotSet | Mean         | Error       | StdDev      | Median       | Ratio  | RatioSD | Gen0     | Gen1     | Gen2     | Allocated  | Alloc Ratio |
|----------------------------------- |------ |----------- |------- |-------------:|------------:|------------:|-------------:|-------:|--------:|---------:|---------:|---------:|-----------:|------------:|
| **Adaptive_StructArray_TouchSkewed**   | **1000**  | **20000**      | **64**     |     **3.048 ms** |   **0.1360 ms** |   **0.4011 ms** |     **2.937 ms** |   **1.00** |    **0.00** |  **15.6250** |        **-** |        **-** |   **68.74 KB** |        **1.00** |
| Baseline_LinkedList_TouchSkewed    | 1000  | 20000      | 64     |     5.165 ms |   0.1144 ms |   0.3189 ms |     5.152 ms |   1.71 |    0.26 |  23.4375 |        - |        - |  116.42 KB |        1.69 |
| Baseline_SortEachTouch_TouchSkewed | 1000  | 20000      | 64     |   473.185 ms |   9.0012 ms |   8.8404 ms |   470.435 ms | 145.08 |   10.18 |        - |        - |        - | 1327.82 KB |       19.32 |
| Adaptive_StructArray_MixedChurn    | 1000  | 20000      | 64     |     2.750 ms |   0.0528 ms |   0.0965 ms |     2.726 ms |   0.92 |    0.10 |  15.6250 |        - |        - |   68.66 KB |        1.00 |
| Baseline_LinkedList_MixedChurn     | 1000  | 20000      | 64     |     5.761 ms |   0.1896 ms |   0.5316 ms |     5.723 ms |   1.91 |    0.32 |  39.0625 |   7.8125 |        - |  191.27 KB |        2.78 |
| Baseline_SortEachTouch_MixedChurn  | 1000  | 20000      | 64     |   177.329 ms |   3.5451 ms |   9.0235 ms |   175.790 ms |  59.35 |    7.59 |        - |        - |        - |  583.41 KB |        8.49 |
|                                    |       |            |        |              |             |             |              |        |         |          |          |          |            |             |
| **Adaptive_StructArray_TouchSkewed**   | **10000** | **20000**      | **64**     |    **41.248 ms** |   **0.8234 ms** |   **2.0958 ms** |    **40.960 ms** |   **1.00** |    **0.00** | **153.8462** | **153.8462** | **153.8462** |  **666.48 KB** |        **1.00** |
| Baseline_LinkedList_TouchSkewed    | 10000 | 20000      | 64     |    94.365 ms |   2.8809 ms |   8.4945 ms |    91.393 ms |   2.29 |    0.24 | 200.0000 |        - |        - | 1136.02 KB |        1.70 |
| Baseline_SortEachTouch_TouchSkewed | 10000 | 20000      | 64     | 6,055.300 ms | 131.3551 ms | 368.3339 ms | 5,996.462 ms | 147.28 |   11.12 |        - |        - |        - | 1995.79 KB |        2.99 |
| Adaptive_StructArray_MixedChurn    | 10000 | 20000      | 64     |   209.494 ms |   5.6292 ms |  16.4207 ms |   207.566 ms |   5.09 |    0.43 |        - |        - |        - |  666.44 KB |        1.00 |
| Baseline_LinkedList_MixedChurn     | 10000 | 20000      | 64     |   396.904 ms |   9.2494 ms |  27.1268 ms |   393.493 ms |   9.53 |    0.85 |        - |        - |        - |  1293.6 KB |        1.94 |
| Baseline_SortEachTouch_MixedChurn  | 10000 | 20000      | 64     | 4,929.176 ms |  98.1238 ms | 255.0368 ms | 4,919.791 ms | 119.56 |    8.03 |        - |        - |        - | 1834.16 KB |        2.75 |
