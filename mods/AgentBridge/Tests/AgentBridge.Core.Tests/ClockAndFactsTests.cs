using AgentBridge.Core;
using Xunit;

public class ClockAndFactsTests
{
    private static ClockSeen Paused(bool byAgent)
    {
        return new ClockSeen { GameLoaded = true, Tick = 4135246, Day = 13, Quadrum = "Aprimay", Year = 5501, Hour = 14.24, Speed = "paused", PausedByAgent = byAgent };
    }

    [Fact]
    public void TheStampShowsTheDateAndWhoPaused()
    {
        Assert.Equal(
            "{\"tick\":4135246,\"date\":\"13 Aprimay 5501\",\"hour\":14.2,\"paused\":true,\"pausedBy\":\"agent\",\"speed\":\"paused\"}",
            Clock.Stamp(Paused(byAgent: true)).ToString());
        Assert.Equal("player", Clock.Stamp(Paused(byAgent: false)).TextOrNull("pausedBy"));
    }

    [Fact]
    public void ADialogWinsOverASpeedSetting()
    {
        ClockSeen seen = Paused(byAgent: true);
        seen.Speed = "fast";
        seen.DialogForcePause = true;

        Json stamp = Clock.Stamp(seen);

        Assert.True(stamp.Get("paused")!.AsBool);
        Assert.Equal("dialog", stamp.TextOrNull("pausedBy"));
    }

    [Fact]
    public void LoadingShowsAsLoading()
    {
        ClockSeen seen = Paused(byAgent: false);
        seen.Speed = "normal";
        seen.LoadingForcePause = true;

        Assert.Equal("loading", Clock.Stamp(seen).TextOrNull("pausedBy"));
    }

    [Fact]
    public void RunningTimeHasNoPausedBy()
    {
        ClockSeen seen = Paused(byAgent: false);
        seen.Speed = "fast";

        Json stamp = Clock.Stamp(seen);

        Assert.False(stamp.Get("paused")!.AsBool);
        Assert.True(stamp.Get("pausedBy")!.IsNull);
    }

    [Fact]
    public void WithNoGameTheStampSaysSo()
    {
        Json stamp = Clock.Stamp(new ClockSeen { GameLoaded = false });

        Assert.Equal("no_game", stamp.TextOrNull("pausedBy"));
        Assert.True(stamp.Get("tick")!.IsNull);
    }

    [Fact]
    public void BleedOutHoursComeFromTicks()
    {
        Assert.Equal(46.9, Facts.Round(Facts.HoursToBleedOut(117250), 1));
        Assert.Null(Facts.HoursToBleedOut(int.MaxValue));
    }

    [Fact]
    public void RunwayDaysUseOnePointSixNutritionPerEater()
    {
        Assert.Equal(7.03, Facts.Round(Facts.RunwayDays(new FoodSeen { Nutrition = 22.5, Eaters = 2 }), 2));
        Assert.Null(Facts.RunwayDays(new FoodSeen { Nutrition = 22.5, Eaters = 0 }));
    }

    [Fact]
    public void SelfTendNeedsAStandingDoctorWithSelfTendOn()
    {
        Assert.Null(Facts.WhyNotSelfTend("Smith", downed: false, selfTend: true, doctorWorkDisabled: false));
        Assert.Equal("Ingrid is downed. Downed pawns do no work.", Facts.WhyNotSelfTend("Ingrid", downed: true, selfTend: true, doctorWorkDisabled: false));
        Assert.Equal("Self-tend is off for Smith.", Facts.WhyNotSelfTend("Smith", downed: false, selfTend: false, doctorWorkDisabled: false));
        Assert.Equal("Smith cannot do Doctor work.", Facts.WhyNotSelfTend("Smith", downed: false, selfTend: true, doctorWorkDisabled: true));
    }

    [Fact]
    public void SnapshotColonistsCarryNumbersNotStrings()
    {
        ColonistRecord smith = new ColonistRecord
        {
            Id = "Human997",
            Name = "Smith",
            MoveSpeedCellsPerSecond = 3.8249,
            HealthFraction = 0.643,
            TicksUntilBleedOut = 117250,
            SelfTend = true,
            MoodFraction = 0.5,
            BreakThresholdFraction = 0.35,
        };
        smith.Thoughts.Add(new ThoughtSeen { Label = "Ate raw food", Mood = -7 });
        smith.Thoughts.Add(new ThoughtSeen { Label = "Good meal", Mood = 3 });

        Json reply = SnapshotReply.Colonist(smith);

        Assert.Equal(3.82, reply.Get("moveSpeedCellsPerSecond")!.AsNumber);
        Assert.Equal(64, reply.Get("healthPercent")!.AsNumber);
        Assert.Equal(46.9, reply.Get("hoursToBleedOut")!.AsNumber);
        Assert.True(reply.Get("canTendSelf")!.AsBool);
        Assert.Equal(50, reply.Get("mood")!.AsNumber);
        Assert.Equal(35, reply.Get("breakAt")!.AsNumber);
        Assert.Equal("Ate raw food", reply.Get("worstThoughts")!.Items[0].TextOrNull("label"));
    }

    [Fact]
    public void SnapshotColonistsListHeldItems()
    {
        ColonistRecord mena = new ColonistRecord { Id = "Human976", Name = "Mena" };
        mena.Held.Add(new HeldItemSeen { Label = "Short bow", Where = "CompInventory", Count = 1, Def = "Bow_Short" });
        mena.Held.Add(new HeldItemSeen { Label = "Arrow (stone) x9", Where = "CompInventory", Count = 9, Def = "CE_Arrow_Stone" });

        Json reply = SnapshotReply.Colonist(mena);

        Assert.Equal(2, reply.Get("inventory")!.Items.Count);
        Assert.Equal("Short bow", reply.Get("inventory")!.Items[0].TextOrNull("label"));
        Assert.Equal("CompInventory", reply.Get("inventory")!.Items[0].TextOrNull("where"));
        Assert.Equal(9, reply.Get("inventory")!.Items[1].NumberOrNull("count"));
        Assert.Equal("CE_Arrow_Stone", reply.Get("inventory")!.Items[1].TextOrNull("def"));
    }
}
