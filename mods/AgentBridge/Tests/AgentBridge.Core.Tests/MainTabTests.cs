using System.Collections.Generic;
using AgentBridge.Core;
using Xunit;

public class MainTabTests
{
    private static MainTabSeen Tab(string id, string label) => new MainTabSeen { Id = id, Label = label };

    [Fact]
    public void AButtonMatchesByDefNameOrLabelInAnyCase()
    {
        Assert.True(MainTabsRules.Matches("quests", "Quests", "Quests"));
        Assert.True(MainTabsRules.Matches("Architect", "Architect", "architect"));
        Assert.False(MainTabsRules.Matches("Quest", "Quests", "Quests"));
    }

    [Fact]
    public void AnUnknownButtonIsNotInListAndNamesTheButtons()
    {
        Refusal refusal = MainTabsRules.UnknownTab("Journal", new[] { "Architect", "Quests", "Menu" });

        Assert.Equal(RefusalCode.NotInList, refusal.Code);
        Assert.Contains("Quests", refusal.Hint);
        Assert.Contains("Menu", refusal.Hint);
    }

    [Fact]
    public void AGreyedOutButtonIsRefusedAsNotNow()
    {
        Refusal refusal = MainTabsRules.DisabledButton("Research");

        Assert.Equal(RefusalCode.NotNow, refusal.Code);
        Assert.Contains("Research", refusal.Message);
    }

    [Fact]
    public void TheListNamesTheOpenTabAndEveryButtonState()
    {
        MainTabSeen open = Tab("Quests", "Quests");
        open.Open = true;
        MainTabSeen hidden = Tab("World", "World");
        hidden.Disabled = true;

        Json reply = MainTabsRules.ListReply("Quests", new[] { open, hidden });

        Assert.Equal("Quests", reply.TextOrNull("openTab"));
        Json tabs = reply.Get("tabs")!;
        Assert.Equal(2, tabs.Items!.Count);
        Json first = tabs.Items[0];
        Assert.Equal("Quests", first.TextOrNull("id"));
        Assert.True(first.Get("open")!.AsBool);
        Json second = tabs.Items[1];
        Assert.Equal("World", second.TextOrNull("id"));
        Assert.True(second.Get("disabled")!.AsBool);
    }

    [Fact]
    public void AClickThatChangesTheOpenTabReportsChanged()
    {
        MainTabSeen quests = Tab("Quests", "Quests");

        Json reply = MainTabsRules.ClickReply(quests, null, "Quests");

        Assert.True(reply.Get("changed")!.AsBool);
        Assert.Equal("Quests", reply.TextOrNull("clicked"));
        Assert.Null(reply.Get("before")!.TextOrNull("openTab"));
        Assert.Equal("Quests", reply.Get("after")!.TextOrNull("openTab"));
    }

    [Fact]
    public void AClickOnTheAlreadyOpenTabReportsUnchanged()
    {
        MainTabSeen quests = Tab("Quests", "Quests");

        Json reply = MainTabsRules.ClickReply(quests, "Quests", "Quests");

        Assert.False(reply.Get("changed")!.AsBool);
        Assert.Contains("already", reply.TextOrNull("message"));
    }
}
