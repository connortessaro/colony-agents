using System.Linq;
using AgentBridge.Core;
using Xunit;

public class ArgumentTests
{
    private static Refusal? CheckTool(string tool, string arguments)
    {
        ToolSpec spec = Tools.Named(tool)!;
        return ArgumentChecker.Check(spec.Name, spec.Arguments, JsonReader.Parse(arguments));
    }

    [Fact]
    public void AcceptsGoodAdvanceArguments()
    {
        Assert.Null(CheckTool("advance", "{\"hours\":2,\"speed\":\"normal\",\"maxRealSeconds\":30,\"stopWhen\":[{\"kind\":\"hostile_within\",\"cells\":7},{\"kind\":\"job_done\",\"pawnId\":\"Human997\"}]}"));
    }

    [Fact]
    public void RefusesAnUnknownArgumentAndNamesTheClosest()
    {
        Refusal refusal = CheckTool("advance", "{\"hours\":2,\"hour\":3}")!;

        Assert.Equal(RefusalCode.UnknownArgument, refusal.Code);
        Assert.Contains("`hours`", refusal.Hint);
    }

    [Fact]
    public void RefusesAnyArgumentToAToolWithoutArguments()
    {
        Refusal refusal = CheckTool("pause", "{\"now\":true}")!;

        Assert.Equal(RefusalCode.UnknownArgument, refusal.Code);
        Assert.Contains("takes no arguments", refusal.Hint);
    }

    [Fact]
    public void RefusesAMissingArgument()
    {
        Assert.Equal(RefusalCode.MissingArgument, CheckTool("advance", "{}")!.Code);
    }

    [Fact]
    public void RefusesAWrongType()
    {
        Assert.Equal(RefusalCode.WrongType, CheckTool("advance", "{\"hours\":\"2\"}")!.Code);
    }

    [Fact]
    public void RefusesANumberOutOfRange()
    {
        Assert.Equal(RefusalCode.OutOfRange, CheckTool("advance", "{\"hours\":30}")!.Code);
        Assert.Equal(RefusalCode.OutOfRange, CheckTool("advance", "{\"hours\":1,\"maxRealSeconds\":101}")!.Code);
    }

    [Fact]
    public void RefusesAChoiceOutsideTheList()
    {
        Assert.Equal(RefusalCode.NotInList, CheckTool("advance", "{\"hours\":1,\"speed\":\"ultrafast\"}")!.Code);
        Assert.Equal(RefusalCode.NotInList, CheckTool("snapshot", "{\"sections\":[\"colonists\",\"weather\"]}")!.Code);
    }

    [Fact]
    public void RefusesAnUnknownStopKind()
    {
        Refusal refusal = CheckTool("advance", "{\"hours\":1,\"stopWhen\":[{\"kind\":\"hostile_close\"}]}")!;

        Assert.Equal(RefusalCode.NotInList, refusal.Code);
        Assert.Contains("stopWhen[0].kind", refusal.Message);
    }

    [Fact]
    public void RefusesAnUnknownArgumentInsideAStopCondition()
    {
        Refusal refusal = CheckTool("advance", "{\"hours\":1,\"stopWhen\":[{\"kind\":\"hostile_within\",\"cells\":5,\"radius\":3}]}")!;

        Assert.Equal(RefusalCode.UnknownArgument, refusal.Code);
        Assert.Contains("stopWhen[0].radius", refusal.Message);
    }

    [Fact]
    public void RefusesAStopConditionWithoutItsArgument()
    {
        Refusal refusal = CheckTool("advance", "{\"hours\":1,\"stopWhen\":[{\"kind\":\"letter\"},{\"kind\":\"bleed_out_under\"}]}")!;

        Assert.Equal(RefusalCode.MissingArgument, refusal.Code);
        Assert.Contains("stopWhen[1].hours", refusal.Message);
    }

    [Fact]
    public void RefusesArgumentsThatAreNotAnObject()
    {
        Assert.Equal(RefusalCode.WrongType, CheckTool("snapshot", "[]")!.Code);
    }

    [Fact]
    public void EveryToolSchemaRefusesExtraProperties()
    {
        foreach (ToolSpec tool in Tools.All)
        {
            Json schema = tool.ToListEntry().Get("inputSchema")!;

            Assert.Equal("object", schema.TextOrNull("type"));
            Assert.False(schema.Get("additionalProperties")!.AsBool);
        }
    }

    [Fact]
    public void EveryStopConditionSchemaRefusesExtraProperties()
    {
        Json stopWhen = Tools.Named("advance")!.ToListEntry().Get("inputSchema")!.Get("properties")!.Get("stopWhen")!;
        Json choices = stopWhen.Get("items")!.Get("oneOf")!;

        Assert.Equal(StopKinds.All.Count, choices.Items.Count);
        Assert.All(choices.Items, choice => Assert.False(choice.Get("additionalProperties")!.AsBool));
        Assert.Equal(
            StopKinds.All.Select(kind => kind.Name),
            choices.Items.Select(choice => choice.Get("properties")!.Get("kind")!.TextOrNull("const")));
    }

    [Fact]
    public void OnlyAdvanceAndPauseChangeTheGame()
    {
        Assert.Equal(new[]
        {
            "draft", "set_pawn", "forbid", "save", "load", "answer_dialog", "advance", "pause", "order", "add_bill", "trade", "start_research", "main_tabs", "world_tile", "caravan", "designate", "letters",
        }, Tools.All.Where(tool => tool.ChangesGame).Select(tool => tool.Name));
        Assert.All(Tools.All, tool => Assert.Equal(!tool.ChangesGame, tool.ToListEntry().Get("annotations")!.Get("readOnlyHint")!.AsBool));
    }
}
