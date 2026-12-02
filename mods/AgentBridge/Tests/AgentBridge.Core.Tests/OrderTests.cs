using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using Xunit;

public class OrderTests
{
    private static Refusal? CheckTool(string arguments)
    {
        ToolSpec spec = Tools.Named("order")!;
        return ArgumentChecker.Check(spec.Name, spec.Arguments, JsonReader.Parse(arguments));
    }

    private static OrdererSeen ReadyPawn() => new OrdererSeen
    {
        Name = "Smith", Spawned = true, CanMove = true, CanManipulate = true, CanBeDrafted = true,
    };

    [Fact]
    public void AnUnknownActionIsRefusedAsNotInList()
    {
        Assert.Equal(RefusalCode.NotInList, CheckTool("{\"pawn\":\"Smith\",\"action\":\"dance\"}")!.Code);
    }

    [Fact]
    public void TheOldColonyToolsArgumentNamesAreRefused()
    {
        Refusal refusal = CheckTool("{\"pawn\":\"Smith\",\"action\":\"move\",\"targetX\":3,\"targetZ\":4}")!;

        Assert.Equal(RefusalCode.UnknownArgument, refusal.Code);
    }

    [Fact]
    public void MovingAndAttackingDraftTheColonistAndTheRestDoNot()
    {
        Assert.Equal(new[] { "move", "attack" }, OrderActions.All.Where(action => action.DraftsPawn).Select(action => action.Name));
    }

    [Fact]
    public void MoveNeedsACell()
    {
        Assert.Equal(RefusalCode.MissingArgument, OrderRules.CheckTarget(OrderActions.Named("move"), false, false, false)!.Code);
        Assert.Null(OrderRules.CheckTarget(OrderActions.Named("move"), true, true, false));
    }

    [Fact]
    public void MoveRefusesATargetPawn()
    {
        Assert.Equal(RefusalCode.UnknownArgument, OrderRules.CheckTarget(OrderActions.Named("move"), false, false, true)!.Code);
    }

    [Fact]
    public void AnXWithoutAZIsRefused()
    {
        Assert.Equal(RefusalCode.MissingArgument, OrderRules.CheckTarget(OrderActions.Named("attack"), true, false, false)!.Code);
    }

    [Fact]
    public void RescueTakesATargetOrACellButNotBoth()
    {
        OrderAction rescue = OrderActions.Named("rescue");

        Assert.Null(OrderRules.CheckTarget(rescue, false, false, true));
        Assert.Null(OrderRules.CheckTarget(rescue, true, true, false));
        Assert.NotNull(OrderRules.CheckTarget(rescue, true, true, true));
        Assert.Equal(RefusalCode.MissingArgument, OrderRules.CheckTarget(rescue, false, false, false)!.Code);
    }

    [Fact]
    public void ADownedColonistTakesNoOrder()
    {
        OrdererSeen pawn = ReadyPawn();
        pawn.Downed = true;

        Refusal refusal = OrderRules.WhyCannotTakeOrder(OrderActions.Named("move"), pawn)!;

        Assert.Equal(RefusalCode.NotNow, refusal.Code);
        Assert.Contains("downed", refusal.Message);
    }

    [Fact]
    public void AColonistWithoutHandsCanMoveButCannotHaul()
    {
        OrdererSeen pawn = ReadyPawn();
        pawn.CanManipulate = false;

        Assert.Null(OrderRules.WhyCannotTakeOrder(OrderActions.Named("move"), pawn));
        Assert.Equal(RefusalCode.NotNow, OrderRules.WhyCannotTakeOrder(OrderActions.Named("haul"), pawn)!.Code);
    }

    [Fact]
    public void APawnInAMentalBreakTakesNoOrder()
    {
        OrdererSeen pawn = ReadyPawn();
        pawn.MentalState = "berserk";

        Assert.NotNull(OrderRules.WhyCannotTakeOrder(OrderActions.Named("tend"), pawn));
    }

    [Fact]
    public void AJobNotTakenAfterTheOldJobEndedSaysSomethingChanged()
    {
        var before = new JobSeen { Def = "Sow", TargetCell = new Cell(4, 4) };
        var now = new JobSeen { Def = "Wait" };

        Refusal refusal = OrderRules.JobNotTaken("Smith", "Goto", before, now, false);

        Assert.Equal(RefusalCode.RefusedByGame, refusal.Code);
        Assert.False(refusal.NothingChanged);
        Assert.False(refusal.ToJson().Get("nothingChanged")!.AsBool);
    }

    [Fact]
    public void AJobNotTakenWhileTheOldJobGoesOnSaysNothingChanged()
    {
        var before = new JobSeen { Def = "Ingest", TargetId = "MealSimple5" };
        var now = new JobSeen { Def = "Ingest", TargetId = "MealSimple5" };

        Assert.True(OrderRules.JobNotTaken("Smith", "Goto", before, now, false).NothingChanged);
    }

    [Fact]
    public void AReplyCarriesBeforeAndAfterAndTheTrapsOnAMove()
    {
        var done = new OrderDone
        {
            PawnId = "Human997", PawnName = "Smith", Action = "move", Changed = true,
            JobBefore = new JobSeen { Def = "Wait_Combat" }, DraftedBefore = false,
            JobAfter = new JobSeen { Def = "Goto", TargetCell = new Cell(121, 108) }, DraftedAfter = true,
            PlannedPath = new List<Cell> { new Cell(121, 110), new Cell(121, 109), new Cell(121, 108) },
            TrapsOnPath = new List<TrapOnRoute> { new TrapOnRoute { Id = "TrapSpike1", X = 121, Z = 108, Step = 2 } },
        };

        Json reply = OrderRules.Reply(done);

        Assert.True(reply.Get("changed")!.AsBool);
        Assert.Equal("Wait_Combat", reply.Get("before")!.TextOrNull("job"));
        Assert.False(reply.Get("before")!.Get("drafted")!.AsBool);
        Assert.Equal("Goto", reply.Get("after")!.TextOrNull("job"));
        Assert.Equal(108, reply.Get("after")!.Get("targetCell")!.NumberOrNull("z"));
        Assert.Equal("TrapSpike1", reply.Get("trapsOnPath")!.Items.Single().TextOrNull("id"));
    }

    [Fact]
    public void AReplyForANonMoveOrderHasNoRoute()
    {
        var done = new OrderDone { PawnId = "Human997", Action = "tend", Changed = true, JobAfter = new JobSeen { Def = "TendPatient", TargetId = "Human5" } };

        Json reply = OrderRules.Reply(done);

        Assert.False(reply.Has("plannedPath"));
        Assert.Equal("Human5", reply.Get("after")!.TextOrNull("targetId"));
    }

    [Fact]
    public void PawnsMatchByIdOrNameInAnyCase()
    {
        Assert.True(PawnNames.Matches("human997", "Human997", "Smith", "Smith", "John Smith"));
        Assert.True(PawnNames.Matches(" john smith ", "Human997", "Smith", "Smith", "John Smith"));
        Assert.False(PawnNames.Matches("Smit", "Human997", "Smith", "Smith", "John Smith"));
    }
}
