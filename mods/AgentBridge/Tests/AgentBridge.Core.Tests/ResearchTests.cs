using System.Collections.Generic;
using AgentBridge.Core;
using Xunit;

public class ResearchTests
{
    private static ResearchSeen Startable() => new ResearchSeen { DefName = "Electricity", Label = "Electricity", CanStartNow = true };

    [Fact]
    public void AProjectMatchesByDefNameOrLabelInAnyCase()
    {
        Assert.True(ResearchRules.Matches("electricity", "Electricity", "electricity"));
        Assert.True(ResearchRules.Matches("Pemmican", "Pemmican", "pemmican"));
        Assert.False(ResearchRules.Matches("electric", "Electricity", "electricity"));
    }

    [Fact]
    public void AnUnknownProjectIsNotInListAndNamesWhatCanStart()
    {
        Refusal refusal = ResearchRules.UnknownProject("Lasers", new[] { "Electricity", "Pemmican" });

        Assert.Equal(RefusalCode.NotInList, refusal.Code);
        Assert.Contains("Pemmican", refusal.Hint);
    }

    [Fact]
    public void AFinishedProjectCannotStart()
    {
        ResearchSeen project = Startable();
        project.Finished = true;

        Assert.Equal(RefusalCode.NotNow, ResearchRules.WhyCannotStart(project)!.Code);
    }

    [Fact]
    public void MissingPrerequisitesAreNamed()
    {
        ResearchSeen project = Startable();
        project.MissingPrerequisites = new List<string> { "Smithing" };

        Assert.Contains("Smithing", ResearchRules.WhyCannotStart(project)!.Message);
    }

    [Fact]
    public void AStartableProjectHasNoRefusal()
    {
        Assert.Null(ResearchRules.WhyCannotStart(Startable()));
    }

    [Fact]
    public void TheReplySaysWhetherTheCurrentProjectChanged()
    {
        Assert.True(ResearchRules.Reply("Pemmican", "Electricity", Startable()).Get("changed")!.AsBool);
        Assert.False(ResearchRules.Reply("Electricity", "Electricity", Startable()).Get("changed")!.AsBool);
        Assert.True(ResearchRules.Reply(null, "Electricity", Startable()).Get("before")!.Get("project")!.IsNull);
    }
}
