using System.Collections.Generic;
using RimMoltGuard;
using Xunit;

public class WaitStopRulesTests
{
    private static readonly List<string> NothingTurnedOff = new List<string>();

    private static ColonistView Colonist(string id, float health = 1f, bool downed = false, bool inMentalState = false, int x = 50, int z = 50)
    {
        return new ColonistView
        {
            Id = id,
            Name = id,
            Position = new MapCell(0, x, z),
            Health = health,
            Downed = downed,
            InMentalState = inMentalState,
        };
    }

    private static GameView Game(int hostiles, params ColonistView[] colonists)
    {
        return new GameView { HostileCount = hostiles, Colonists = new List<ColonistView>(colonists) };
    }

    [Fact]
    public void NothingChangedKeepsWaiting()
    {
        GameView start = Game(2, Colonist("Smith"), Colonist("Wasp"));
        GameView now = Game(2, Colonist("Smith"), Colonist("Wasp"));

        Assert.Null(WaitStopRules.Check(start, now, NothingTurnedOff));
    }

    [Fact]
    public void FirstHostileStopsTheWait()
    {
        WaitStop? stop = WaitStopRules.Check(Game(0, Colonist("Smith")), Game(1, Colonist("Smith")), NothingTurnedOff);

        Assert.Equal("hostileCountIncreased", stop?.Cause);
    }

    [Fact]
    public void MadMuffaloWhileTwoRaidersAreOnTheMapStopsTheWait()
    {
        WaitStop? stop = WaitStopRules.Check(Game(2, Colonist("Smith")), Game(3, Colonist("Smith")), NothingTurnedOff);

        Assert.Equal("hostileCountIncreased", stop?.Cause);
    }

    [Fact]
    public void FewerHostilesKeepsWaiting()
    {
        Assert.Null(WaitStopRules.Check(Game(3, Colonist("Smith")), Game(2, Colonist("Smith")), NothingTurnedOff));
    }

    [Fact]
    public void LostHealthStopsTheWaitAndNamesTheColonist()
    {
        GameView start = Game(0, Colonist("Smith"), Colonist("Wasp"));
        GameView now = Game(0, Colonist("Smith"), Colonist("Wasp", health: 0.9f));

        WaitStop? stop = WaitStopRules.Check(start, now, NothingTurnedOff);

        Assert.Equal("colonistInjured", stop?.Cause);
        Assert.Equal("Wasp", stop?.Colonist?.Id);
    }

    [Fact]
    public void HealingKeepsWaiting()
    {
        Assert.Null(WaitStopRules.Check(Game(0, Colonist("Smith", health: 0.5f)), Game(0, Colonist("Smith", health: 0.6f)), NothingTurnedOff));
    }

    [Fact]
    public void DownedIsReportedBeforeInjured()
    {
        GameView start = Game(0, Colonist("Smith"));
        GameView now = Game(0, Colonist("Smith", health: 0.3f, downed: true));

        Assert.Equal("colonistDowned", WaitStopRules.Check(start, now, NothingTurnedOff)?.Cause);
    }

    [Fact]
    public void ColonistDownedBeforeTheWaitKeepsWaiting()
    {
        GameView start = Game(0, Colonist("Smith", downed: true));
        GameView now = Game(0, Colonist("Smith", downed: true));

        Assert.Null(WaitStopRules.Check(start, now, NothingTurnedOff));
    }

    [Fact]
    public void MentalBreakStopsTheWait()
    {
        GameView start = Game(0, Colonist("Smith"));
        GameView now = Game(0, Colonist("Smith", inMentalState: true));

        Assert.Equal("colonistMentalBreak", WaitStopRules.Check(start, now, NothingTurnedOff)?.Cause);
    }

    [Fact]
    public void ColonistWhoJoinedDuringTheWaitIsNotCompared()
    {
        GameView start = Game(0, Colonist("Smith"));
        GameView now = Game(0, Colonist("Smith"), Colonist("Newcomer", health: 0.2f, downed: true));

        Assert.Null(WaitStopRules.Check(start, now, NothingTurnedOff));
    }

    [Fact]
    public void FireThatStartsCloseToAColonistStopsTheWait()
    {
        GameView start = Game(0, Colonist("Smith", x: 50, z: 50));
        GameView now = Game(0, Colonist("Smith", x: 50, z: 50));
        now.Fires.Add(new MapCell(0, 50 + WaitStopRules.FireDistanceCells, 50));

        Assert.Equal("fireNearColonists", WaitStopRules.Check(start, now, NothingTurnedOff)?.Cause);
    }

    [Fact]
    public void FireOneCellTooFarKeepsWaiting()
    {
        GameView start = Game(0, Colonist("Smith", x: 50, z: 50));
        GameView now = Game(0, Colonist("Smith", x: 50, z: 50));
        now.Fires.Add(new MapCell(0, 50 + WaitStopRules.FireDistanceCells + 1, 50));

        Assert.Null(WaitStopRules.Check(start, now, NothingTurnedOff));
    }

    [Fact]
    public void FireOnAnotherMapKeepsWaiting()
    {
        GameView start = Game(0, Colonist("Smith", x: 50, z: 50));
        GameView now = Game(0, Colonist("Smith", x: 50, z: 50));
        now.Fires.Add(new MapCell(1, 50, 50));

        Assert.Null(WaitStopRules.Check(start, now, NothingTurnedOff));
    }

    [Fact]
    public void FireAlreadyCloseWhenTheWaitBeganKeepsWaiting()
    {
        GameView start = Game(0, Colonist("Smith", x: 50, z: 50));
        start.Fires.Add(new MapCell(0, 52, 50));
        GameView now = Game(0, Colonist("Smith", x: 50, z: 50));
        now.Fires.Add(new MapCell(0, 52, 50));
        now.Fires.Add(new MapCell(0, 53, 50));

        Assert.Null(WaitStopRules.Check(start, now, NothingTurnedOff));
    }

    public static IEnumerable<object[]> OneCauseEach()
    {
        GameView burning = Game(0, Colonist("Smith"));
        burning.Fires.Add(new MapCell(0, 51, 50));

        yield return new object[] { "colonistDowned", Game(0, Colonist("Smith", downed: true)) };
        yield return new object[] { "colonistMentalBreak", Game(0, Colonist("Smith", inMentalState: true)) };
        yield return new object[] { "hostileCountIncreased", Game(1, Colonist("Smith")) };
        yield return new object[] { "colonistInjured", Game(0, Colonist("Smith", health: 0.8f)) };
        yield return new object[] { "fireNearColonists", burning };
    }

    [Theory]
    [MemberData(nameof(OneCauseEach))]
    public void EachCauseStopsTheWaitWhenOnAndKeepsWaitingWhenOff(string cause, GameView now)
    {
        GameView start = Game(0, Colonist("Smith"));

        Assert.Equal(cause, WaitStopRules.Check(start, now, NothingTurnedOff)?.Cause);
        Assert.Null(WaitStopRules.Check(start, now, new List<string> { cause }));
    }

    [Fact]
    public void EveryCauseIsListedForTheSettingsWindow()
    {
        Assert.Equal(
            new[] { "colonistDowned", "colonistMentalBreak", "hostileCountIncreased", "colonistInjured", "fireNearColonists" },
            StopCauses.All);
    }
}
