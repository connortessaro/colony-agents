using AgentBridge.Core;
using Xunit;

public class TradeTests
{
    private static Refusal? CheckTool(string tool, string arguments)
    {
        ToolSpec spec = Tools.Named(tool)!;
        return ArgumentChecker.Check(spec.Name, spec.Arguments, JsonReader.Parse(arguments));
    }

    private static NegotiatorSeen ReadyNegotiator() => new NegotiatorSeen { Name = "Ingrid", Spawned = true, CanTalk = true };

    [Fact]
    public void AZeroQuantityIsOutOfRange()
    {
        Assert.Equal(RefusalCode.OutOfRange, TradeRules.CheckQuantity(0)!.Code);
    }

    [Fact]
    public void AFractionalQuantityIsRefused()
    {
        Assert.Equal(RefusalCode.WrongType, TradeRules.CheckQuantity(1.5)!.Code);
    }

    [Fact]
    public void BuyingAndSellingAreBothAllowed()
    {
        Assert.Null(TradeRules.CheckQuantity(5));
        Assert.Null(TradeRules.CheckQuantity(-5));
    }

    [Fact]
    public void ANegotiatorWhoCannotTalkIsRefused()
    {
        NegotiatorSeen negotiator = ReadyNegotiator();
        negotiator.CanTalk = false;

        Assert.Equal(RefusalCode.NotNow, TradeRules.WhyCannotNegotiate(negotiator)!.Code);
        Assert.Null(TradeRules.WhyCannotNegotiate(ReadyNegotiator()));
    }

    [Fact]
    public void ANegotiatorWithoutSocialIsRefused()
    {
        NegotiatorSeen negotiator = ReadyNegotiator();
        negotiator.SocialDisabled = true;

        Assert.NotNull(TradeRules.WhyCannotNegotiate(negotiator));
    }

    [Fact]
    public void NoTraderOnTheMapIsNotNowAndAWrongNameIsNotFound()
    {
        Assert.Equal(RefusalCode.NotNow, TradeRules.NoTrader("any", new string[0]).Code);
        Refusal wrongName = TradeRules.NoTrader("Bob", new[] { "Ada (Human5, bulk goods trader)" });
        Assert.Equal(RefusalCode.NotFound, wrongName.Code);
        Assert.Contains("Ada", wrongName.Hint);
    }

    [Fact]
    public void AnyTraderIsTheDefault()
    {
        Assert.True(TradeRules.WantsAnyTrader(null));
        Assert.True(TradeRules.WantsAnyTrader("ANY"));
        Assert.False(TradeRules.WantsAnyTrader("Ada"));
    }

    [Fact]
    public void AnItemMatchesByDefNameDefLabelOrRowLabel()
    {
        Assert.True(TradeRules.ItemMatches("medicineherbal", "MedicineHerbal", "herbal medicine", "Herbal medicine"));
        Assert.True(TradeRules.ItemMatches("Herbal Medicine", "MedicineHerbal", "herbal medicine", "Herbal medicine"));
        Assert.False(TradeRules.ItemMatches("medicine", "MedicineHerbal", "herbal medicine", "Herbal medicine"));
    }

    [Fact]
    public void ShortSilverIsNotNowWithTheCostInTheMessage()
    {
        Refusal refusal = TradeRules.NotEnoughSilver(10, "herbal medicine", 180, 40);

        Assert.Equal(RefusalCode.NotNow, refusal.Code);
        Assert.Contains("180", refusal.Message);
    }

    [Fact]
    public void ATradeReplyShowsSilverAndCountBeforeAndAfter()
    {
        Json reply = TradeRules.TradeReply(new TradeDone
        {
            Trader = "Ada", Item = "herbal medicine", Quantity = 3, Cost = 54,
            ColonySilverBefore = 200, ColonySilverAfter = 146, ColonyCountBefore = 0, ColonyCountAfter = 3,
        });

        Assert.True(reply.Get("changed")!.AsBool);
        Assert.Equal(200, reply.Get("before")!.NumberOrNull("colonySilver"));
        Assert.Equal(146, reply.Get("after")!.NumberOrNull("colonySilver"));
        Assert.Equal(3, reply.Get("after")!.NumberOrNull("colonyCount"));
    }

    [Fact]
    public void TradeNeedsAQuantity()
    {
        Assert.Equal(RefusalCode.MissingArgument, CheckTool("trade", "{\"negotiator\":\"Ingrid\",\"item\":\"MedicineHerbal\"}")!.Code);
    }
}
