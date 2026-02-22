#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AdaptiveCollections;
using Xunit;

namespace AdaptiveCollections.Tests;

public class AdaptiveHotListTests
{
    [Fact]
    public void Add_And_Enumerate_PreservesInsertionOrder_Initially()
    {
        var list = new AdaptiveHotList<string, int>(capacity: 4);

        list.Add("a", 1);
        list.Add("b", 2);
        list.Add("c", 3);

        Assert.Equal(new[] { "a", "b", "c" }, Keys(list));
        Assert.Equal(3, list.Count);
    }

    [Fact]
    public void TryGet_TouchesItem_And_MovesItTowardFront()
    {
        var list = new AdaptiveHotList<string, int>(capacity: 4, accessBoost: 5, decayPerTick: 0.1);
        list.Add("a", 1);
        list.Add("b", 2);
        list.Add("c", 3);

        Assert.True(list.TryGet("b", out var value));
        Assert.Equal(2, value);

        Assert.Equal(new[] { "b", "a", "c" }, Keys(list));
    }

    [Fact]
    public void AddOrUpdate_UpdatesValue_And_Touches()
    {
        var list = new AdaptiveHotList<string, string>(accessBoost: 10);
        list.Add("x", "old");
        list.Add("y", "y");

        list.AddOrUpdate("x", "new");

        Assert.True(list.TryPeek("x", out var v));
        Assert.Equal("new", v);
        Assert.Equal(new[] { "x", "y" }, Keys(list));
    }

    [Fact]
    public void UntouchedElement_LosesEffectiveWeight_WhenOtherTouchesAdvanceTicks()
    {
        var list = new AdaptiveHotList<string, int>(accessBoost: 2, decayPerTick: 1.0, newItemWeight: 1.0);
        list.Add("a", 1);
        list.Add("b", 2);

        Assert.True(list.TryGetEffectiveWeight("a", out var before));

        list.Touch("b");
        list.Touch("b");
        list.Touch("b");

        Assert.True(list.TryGetEffectiveWeight("a", out var after));
        Assert.True(after < before);
    }

    [Fact]
    public void MultipleTouches_PrioritizeHotElements()
    {
        var list = new AdaptiveHotList<string, int>(accessBoost: 3.0, decayPerTick: 0.25);
        list.Add("a", 1);
        list.Add("b", 2);
        list.Add("c", 3);

        list.Touch("c");
        list.Touch("c");
        list.Touch("b");

        var keys = Keys(list);
        Assert.Equal("c", keys[0]);
        Assert.Equal("b", keys[1]);
    }

    [Fact]
    public void Remove_UnlinksNode_And_ReusesCapacityWithoutBreakingOrder()
    {
        var list = new AdaptiveHotList<string, int>(capacity: 2);
        list.Add("a", 1);
        list.Add("b", 2);
        list.Add("c", 3); // force grow

        Assert.True(list.Remove("b"));
        Assert.False(list.ContainsKey("b"));
        Assert.Equal(new[] { "a", "c" }, Keys(list));

        list.Add("d", 4);
        Assert.Equal(3, list.Count);
        Assert.Equal(new[] { "a", "c", "d" }, Keys(list));
    }

    [Fact]
    public void TryGetAt_TouchesByRank_AndReorders()
    {
        var list = new AdaptiveHotList<string, int>(accessBoost: 10);
        list.Add("a", 1);
        list.Add("b", 2);
        list.Add("c", 3);

        Assert.True(list.TryGetAt(2, out var value));
        Assert.Equal(3, value);
        Assert.Equal(new[] { "c", "a", "b" }, Keys(list));
    }

    [Fact]
    public void Normalize_PreservesCurrentEffectiveWeights()
    {
        var list = new AdaptiveHotList<string, int>(accessBoost: 2.5, decayPerTick: 0.5);
        list.Add("a", 1);
        list.Add("b", 2);
        list.Add("c", 3);

        list.Touch("b");
        list.Touch("c");
        list.Touch("c");
        list.Touch("a");

        Assert.True(list.TryGetEffectiveWeight("a", out var a1));
        Assert.True(list.TryGetEffectiveWeight("b", out var b1));
        Assert.True(list.TryGetEffectiveWeight("c", out var c1));

        list.Normalize();

        Assert.True(list.TryGetEffectiveWeight("a", out var a2));
        Assert.True(list.TryGetEffectiveWeight("b", out var b2));
        Assert.True(list.TryGetEffectiveWeight("c", out var c2));

        Assert.Equal(a1, a2, 8);
        Assert.Equal(b1, b2, 8);
        Assert.Equal(c1, c2, 8);
    }

    [Fact]
    public void TopValues_ReturnsCurrentHeadOrder()
    {
        var list = new AdaptiveHotList<string, int>(accessBoost: 5);
        list.Add("a", 1);
        list.Add("b", 2);
        list.Add("c", 3);
        list.Add("d", 4);

        list.Touch("d");
        list.Touch("c");
        list.Touch("d");

        var top = list.TopValues(2);
        Assert.Equal(new[] { 4, 3 }, top);
    }

    [Fact]
    public void Clear_ResetsState()
    {
        var list = new AdaptiveHotList<string, int>();
        list.Add("a", 1);
        list.Add("b", 2);
        list.Touch("a");
        list.Clear();

        Assert.Equal(0, list.Count);
        Assert.False(list.ContainsKey("a"));

        list.Add("x", 42);
        Assert.True(list.TryGet("x", out var value));
        Assert.Equal(42, value);
        Assert.Equal(new[] { "x" }, Keys(list));
    }

    [Fact]
    public void RandomizedSmoke_MatchesReferenceMembershipAndValues()
    {
        var rng = new Random(1234);
        var list = new AdaptiveHotList<int, int>(capacity: 8, accessBoost: 3, decayPerTick: 0.2);
        var model = new Dictionary<int, int>();

        for (int i = 0; i < 2_000; i++)
        {
            int op = rng.Next(4);
            int key = rng.Next(0, 80);

            switch (op)
            {
                case 0: // add/update
                    int val = rng.Next();
                    list.AddOrUpdate(key, val);
                    model[key] = val;
                    break;

                case 1: // remove
                    bool r1 = list.Remove(key);
                    bool r2 = model.Remove(key);
                    Assert.Equal(r2, r1);
                    break;

                case 2: // tryget
                    bool g1 = list.TryGet(key, out var lv);
                    bool g2 = model.TryGetValue(key, out var mv);
                    Assert.Equal(g2, g1);
                    if (g1) Assert.Equal(mv, lv);
                    break;

                case 3: // touch
                    bool t1 = list.Touch(key);
                    bool t2 = model.ContainsKey(key);
                    Assert.Equal(t2, t1);
                    break;
            }
        }

        Assert.Equal(model.Count, list.Count);
        foreach (var (k, v) in model)
        {
            Assert.True(list.TryPeek(k, out var got));
            Assert.Equal(v, got);
        }
    }

    [Fact]
    public void BaselineImplementations_SmokeContract()
    {
        IAdaptiveHotCollection<string, int>[] impls =
        {
            new LinkedAdaptiveHotList<string, int>(),
            new SortedBaselineHotList<string, int>()
        };

        foreach (var list in impls)
        {
            list.Add("a", 1);
            list.Add("b", 2);
            list.Add("c", 3);
            list.Touch("c");
            list.Touch("b");

            Assert.True(list.TryGet("a", out var a));
            Assert.Equal(1, a);

            Assert.True(list.Remove("b"));
            Assert.False(list.ContainsKey("b"));

            var top = list.TopValues(2);
            Assert.True(top.Count is 1 or 2);

            list.Clear();
            Assert.Equal(0, list.Count);
        }
    }

    private static string[] Keys(IAdaptiveHotCollection<string, int> list) => list.Select(x => x.Key).ToArray();
    private static string[] Keys(IAdaptiveHotCollection<string, string> list) => list.Select(x => x.Key).ToArray();
}
