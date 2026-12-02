using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using Xunit;
using static World;

public class AdvanceRunTests
{
    private static AdvanceRequest Request(string arguments)
    {
        return AdvanceRequest.FromArguments(JsonReader.Parse(arguments));
    }

    private static AdvanceRun Started(string arguments, Observation start, double realSeconds = 0)
    {
        AdvanceRun? run = AdvanceRun.Start(Request(arguments), start, null, realSeconds, out Refusal? refusal);
        Assert.Null(refusal);
        return run!;
    }

    private static FrameSeen QuietFrame() => new FrameSeen();

    [Fact]
    public void LeavingOutStopWhenTurnsOnTheDefaultList()
    {
        AdvanceRequest request = Request("{\"hours\":2}");

        Assert.Equal(StopKinds.DefaultList().Select(rule => rule.Kind.Name), request.Rules.Select(rule => rule.Kind.Name));
        Assert.Equal("fast", request.Speed);
        Assert.Equal(90, request.MaxRealSeconds);
    }

    [Fact]
    public void StopsWithHoursDoneWhenTheHoursRunOut()
    {
        AdvanceRun run = Started("{\"hours\":0.01,\"stopWhen\":[]}", At(1000));

        Assert.Null(run.OnTick(At(1024), 1));
        AdvanceStop stop = run.OnTick(At(1025), 2)!;

        Assert.Equal(StopReason.HoursDone, stop.Because);
        Assert.Equal(1025, stop.AtTick);
        Assert.Equal(0.01, stop.GameHoursRun);
        Assert.Equal(2, stop.RealSecondsRun);
    }

    [Fact]
    public void TheMuffaloCaseStopsOnTheTickItArrives()
    {
        AdvanceRun run = Started("{\"hours\":2}", At(1000, Raider("Wasp")));

        Assert.Null(run.OnTick(At(1001, Raider("Wasp")), 0.1));
        AdvanceStop stop = run.OnTick(At(1002, Raider("Wasp"), Manhunter("Muffalo1234")), 0.2)!;

        Assert.Equal("hostile_count_up", stop.Because);
        Assert.Equal(1002, stop.AtTick);
        Assert.Contains("mental_break", stop.AlsoFired);
        Json reply = stop.ToJson();
        Assert.Equal("hostile_count_up", reply.Get("stopped")!.TextOrNull("because"));
        Assert.Equal(2, reply.Get("facts")!.Get("hostilesNow")!.AsNumber);
    }

    [Fact]
    public void AConditionTrueAtTheStartIsReportedAndDoesNotStop()
    {
        AdvanceRun run = Started("{\"hours\":1,\"stopWhen\":[{\"kind\":\"hostile_within\",\"cells\":15}]}", At(0, Raider("Wasp", x: 112)));

        AdvanceStop? stop = run.OnTick(At(1, Raider("Wasp", x: 111)), 0);
        Assert.Null(stop);
        AdvanceStop done = run.OnTick(At(2500, Raider("Wasp", x: 111)), 30)!;

        Json already = done.ToJson().Get("alreadyTrueAtStart")!.Items.Single();
        Assert.Equal("hostile_within", already.TextOrNull("kind"));
        Assert.Equal("Wasp was 12 cells from Smith.", already.TextOrNull("detail"));
    }

    [Fact]
    public void CostlyConditionsRunOnlyOnTheirTicks()
    {
        AdvanceRun run = Started("{\"hours\":1,\"stopWhen\":[{\"kind\":\"fire_near_colonist\",\"cells\":12},{\"kind\":\"food_runway_under\",\"days\":2}]}", At(0));

        Assert.False(run.Due(1).FiresAndBeds);
        Assert.True(run.Due(60).FiresAndBeds);
        Assert.False(run.Due(60).Food);
        Assert.True(run.Due(250).Food);
        Assert.True(run.Due(3000).FiresAndBeds && run.Due(3000).Food);
    }

    [Fact]
    public void ADialogStopsTheAdvanceOnTheNextFrame()
    {
        AdvanceRun run = Started("{\"hours\":2,\"stopWhen\":[]}", At(0));
        DialogSeen dialog = new DialogSeen { WindowId = 41, Kind = "Dialog_MessageBox", Title = "Research finished", Text = "Pemmican is done.", Choices = new List<string> { "OK" } };

        AdvanceStop stop = run.OnFrame(new FrameSeen { Dialog = dialog }, 2000, 11.2, () => At(2000))!;

        Assert.Equal(StopReason.DialogOpened, stop.Because);
        Json facts = stop.ToJson().Get("facts")!.Get("dialog")!;
        Assert.Equal(41, facts.Get("windowId")!.AsNumber);
        Assert.Equal("OK", facts.Get("choices")!.Items.Single().TextOrNull("label"));
    }

    [Fact]
    public void AnAdvanceThatStartsUnderADialogIsRefused()
    {
        DialogSeen dialog = new DialogSeen { WindowId = 41, Kind = "Dialog_MessageBox" };

        AdvanceRun? run = AdvanceRun.Start(Request("{\"hours\":2}"), At(0), dialog, 0, out Refusal? refusal);

        Assert.Null(run);
        Assert.Equal(RefusalCode.NotNow, refusal!.Code);
        Assert.Equal(41, refusal.Facts!.Get("dialog")!.Get("windowId")!.AsNumber);
    }

    [Fact]
    public void AnAdvanceWithNoColonistIsRefused()
    {
        AdvanceRun.Start(Request("{\"hours\":2}"), At(0, new ColonistSeen[0]), null, 0, out Refusal? refusal);

        Assert.Equal(RefusalCode.NotNow, refusal!.Code);
    }

    [Fact]
    public void StopsAtTheRealTimeLimit()
    {
        AdvanceRun run = Started("{\"hours\":24,\"maxRealSeconds\":5}", At(0), realSeconds: 100);

        Assert.Null(run.OnFrame(QuietFrame(), 10, 104.9, () => At(10)));
        AdvanceStop stop = run.OnFrame(QuietFrame(), 11, 105, () => At(11))!;

        Assert.Equal(StopReason.RealTimeLimit, stop.Because);
        Assert.Equal(5, stop.RealSecondsRun);
    }

    [Fact]
    public void APauseBySomeoneElseThatCameWithALetterReportsTheLetter()
    {
        AdvanceRun run = Started("{\"hours\":2}", At(0));
        Observation withLetter = At(77, new[] { Colonist("Smith") }, letters: new[] { new LetterSeen { Id = 9, Label = "Raid" } });

        AdvanceStop stop = run.OnFrame(new FrameSeen { PausedBySomeoneElse = true }, 77, 3, () => withLetter)!;

        Assert.Equal("letter", stop.Because);
    }

    [Fact]
    public void APauseBySomeoneElseWithNothingNewIsPlayerPaused()
    {
        AdvanceRun run = Started("{\"hours\":2}", At(0));

        AdvanceStop stop = run.OnFrame(new FrameSeen { PausedBySomeoneElse = true }, 77, 3, () => At(77))!;

        Assert.Equal(StopReason.PlayerPaused, stop.Because);
    }

    [Fact]
    public void AnUnloadedGameEndsTheAdvance()
    {
        AdvanceRun run = Started("{\"hours\":2}", At(0));

        Assert.Equal(StopReason.GameUnloaded, run.OnFrame(new FrameSeen { GameChanged = true }, 5, 1, () => At(5))!.Because);
    }

    [Fact]
    public void AJobDoneForAnUnknownPawnIsRefusedAtTheStart()
    {
        AdvanceRun.Start(Request("{\"hours\":1,\"stopWhen\":[{\"kind\":\"job_done\",\"pawnId\":\"Human1\"}]}"), At(0), null, 0, out Refusal? refusal);

        Assert.Equal(RefusalCode.NotFound, refusal!.Code);
    }
}
