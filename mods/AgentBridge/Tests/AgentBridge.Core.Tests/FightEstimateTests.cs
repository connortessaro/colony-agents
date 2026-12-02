using System;
using AgentBridge.Core;
using Xunit;

public class FightEstimateTests
{
    private static FighterSeen Fighter(string id, double speed, double healthFraction = 1.0, double? ranged = null, double? melee = null, double? range = null)
    {
        return new FighterSeen
        {
            Id = id,
            MoveSpeedCellsPerSecond = speed,
            HealthFraction = healthFraction,
            WeaponLabel = "weapon",
            RangeCells = range,
            RangedDamagePerSecond = ranged,
            MeleeDamagePerSecond = melee,
        };
    }

    [Fact]
    public void FasterFighterIsNamedWithTheGap()
    {
        var drawn = FightEstimate.Compare(Fighter("a", 3.82), Fighter("b", 4.31), 41);
        Assert.Equal("b", drawn.Get("faster")!.AsText);
        Assert.Equal(0.49, drawn.Get("speedGapCellsPerSecond")!.AsNumber);
        Assert.Equal(83.7, drawn.Get("secondsUntilBReachesA")!.AsNumber, 1);
    }

    [Fact]
    public void EstimateIsLabelledAndNamesTheFirstDowned()
    {
        var a = Fighter("a", 3.0, healthFraction: 0.51, ranged: 2.1, range: 23.9);
        var b = Fighter("b", 3.5, melee: 3.9);
        var drawn = FightEstimate.Compare(a, b, 12);
        var estimate = drawn.Get("estimate")!;
        Assert.Equal("estimate, not a fact", estimate.Get("label")!.AsText);
        Assert.Equal("a", estimate.Get("likelyFirstDowned")!.AsText);
        Assert.Contains("damage per second", estimate.Get("basis")!.AsText);
    }

    [Fact]
    public void AtRangeTheBestNumberCounts()
    {
        var shooter = Fighter("a", 3.0, ranged: 5.0, melee: 1.0, range: 20.0);
        Assert.Equal(5.0, FightEstimate.DamagePerSecondWithin(shooter.RangedDamagePerSecond, shooter.MeleeDamagePerSecond, shooter.RangeCells, 30));
    }

    [Fact]
    public void WithoutARangedNumberOnlyMeleeCounts()
    {
        var brawler = Fighter("a", 3.0, melee: 1.0);
        Assert.Equal(1.0, FightEstimate.DamagePerSecondWithin(brawler.RangedDamagePerSecond, brawler.MeleeDamagePerSecond, brawler.RangeCells, 30));
    }

    [Fact]
    public void EqualSpeedsReportEvenAndNoContactTime()
    {
        var drawn = FightEstimate.Compare(Fighter("a", 4.0), Fighter("b", 4.0), 41);
        Assert.Equal("even", drawn.Get("faster")!.AsText);
        Assert.True(drawn.Get("secondsUntilBReachesA")!.Kind == JsonKind.Null);
    }
}
