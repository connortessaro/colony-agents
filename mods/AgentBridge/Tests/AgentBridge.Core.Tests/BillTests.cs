using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using Xunit;

public class BillTests
{
    private static Refusal? CheckTool(string tool, string arguments)
    {
        ToolSpec spec = Tools.Named(tool)!;
        return ArgumentChecker.Check(spec.Name, spec.Arguments, JsonReader.Parse(arguments));
    }

    private static readonly List<RecipeSeen> Stove = new List<RecipeSeen>
    {
        new RecipeSeen { DefName = "CookMealSimple", Label = "Cook simple meal" },
        new RecipeSeen { DefName = "Make_Pemmican", Label = "Make pemmican" },
    };

    [Fact]
    public void ACellWithNoBillGiverIsNotFound()
    {
        Refusal refusal = BillRules.NoBillGiver(5, 6, new[] { "granite wall" });

        Assert.Equal(RefusalCode.NotFound, refusal.Code);
        Assert.Contains("granite wall", refusal.Message);
    }

    [Fact]
    public void AnEmptyCellIsNotFoundToo()
    {
        Assert.Equal(RefusalCode.NotFound, BillRules.NoBillGiver(5, 6, new string[0]).Code);
    }

    [Fact]
    public void ARecipeMatchesByDefNameOrLabelInAnyCase()
    {
        Assert.Equal("CookMealSimple", BillRules.MatchRecipe(Stove, "cookmealsimple")!.DefName);
        Assert.Equal("Make_Pemmican", BillRules.MatchRecipe(Stove, "make pemmican")!.DefName);
        Assert.Null(BillRules.MatchRecipe(Stove, "cook fine meal"));
    }

    [Fact]
    public void AnUnknownRecipeIsNotInListAndNamesWhatTheBenchOffers()
    {
        Refusal refusal = BillRules.UnknownRecipe("Fueled stove", "cook fine meal", Stove);

        Assert.Equal(RefusalCode.NotInList, refusal.Code);
        Assert.Contains("CookMealSimple", refusal.Hint);
    }

    [Fact]
    public void CountingBillsNeedAWholeCount()
    {
        Assert.Null(BillRules.CheckCount("forever", null));
        Assert.Equal(RefusalCode.MissingArgument, BillRules.CheckCount("count", null)!.Code);
        Assert.Equal(RefusalCode.WrongType, BillRules.CheckCount("untilYouHave", 2.5)!.Code);
        Assert.Null(BillRules.CheckCount("untilYouHave", 10));
    }

    [Fact]
    public void AFullBillStackIsRefused()
    {
        Assert.Equal(RefusalCode.NotNow, BillRules.StackFull("Fueled stove", 15, 15)!.Code);
        Assert.Null(BillRules.StackFull("Fueled stove", 14, 15));
    }

    [Fact]
    public void RepeatModesMapToTheGameDefNamesBothWays()
    {
        Assert.Equal("TargetCount", BillRepeatModes.DefName("untilYouHave"));
        Assert.Equal("count", BillRepeatModes.NameOf("RepeatCount"));
        Assert.Null(BillRepeatModes.NameOf("SomethingNew"));
    }

    [Fact]
    public void AnUnknownRepeatModeIsRefusedAsNotInList()
    {
        Assert.Equal(RefusalCode.NotInList, CheckTool("add_bill", "{\"x\":1,\"z\":1,\"recipe\":\"CookMealSimple\",\"repeatMode\":\"always\"}")!.Code);
    }

    [Fact]
    public void ACountBelowOneIsOutOfRange()
    {
        Assert.Equal(RefusalCode.OutOfRange, CheckTool("add_bill", "{\"x\":1,\"z\":1,\"recipe\":\"CookMealSimple\",\"repeatMode\":\"count\",\"count\":0}")!.Code);
    }

    [Fact]
    public void AnAddedBillReplyShowsTheStackBeforeAndAfter()
    {
        var added = new BillSeen { Label = "Cook simple meal x10", Recipe = "CookMealSimple", RepeatMode = "count", Count = 10 };

        Json reply = BillRules.AddReply("Fueled stove", "FueledStove12", added, new BillSeen[0], new[] { added }, "Added.");

        Assert.True(reply.Get("changed")!.AsBool);
        Assert.Empty(reply.Get("before")!.Get("bills")!.Items);
        Assert.Equal(10, reply.Get("after")!.Get("bills")!.Items.Single().NumberOrNull("count"));
    }
}
