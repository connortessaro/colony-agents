using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using Xunit;

public class EventDiffsTests
{
    private static Dictionary<string, DiffInput> State(params (string Id, string Name, bool Downed, string? Mental, int Injuries)[] entries)
    {
        var map = new Dictionary<string, DiffInput>();
        foreach (var entry in entries)
        {
            map[entry.Id + "|" + entry.Name] = new DiffInput
            {
                Id = entry.Id, Name = entry.Name, Downed = entry.Downed, MentalState = entry.Mental, InjuryCount = entry.Injuries,
            };
        }
        return map;
    }

    private static DiffInput Now(string id, string name, bool downed = false, string? mental = null, int injuries = 0)
    {
        return new DiffInput { Id = id, Name = name, Downed = downed, MentalState = mental, InjuryCount = injuries };
    }

    [Fact]
    public void NewInjuryFiresButKnownStateDoesNot()
    {
        var before = State(("Human1", "Smith", false, null, 1));
        var events = EventDiffs.ColonistEvents(100, before, new[] { Now("Human1", "Smith", injuries: 1) });
        Assert.Empty(events);

        var after = EventDiffs.ColonistEvents(100, before, new[] { Now("Human1", "Smith", injuries: 2) });
        Assert.Single(after);
        Assert.Equal("injury", after[0].Item2);
    }

    [Fact]
    public void DownedAndMentalBreakFireOnTheirEdges()
    {
        var before = State(("Human1", "Smith", false, null, 0));
        var now = new[] { Now("Human1", "Smith", downed: true, mental: "Berserk", injuries: 3) };
        var events = EventDiffs.ColonistEvents(100, before, now);
        Assert.Equal(3, events.Count);
        Assert.Contains(events, e => e.Item2 == "downed");
        Assert.Contains(events, e => e.Item2 == "mental_break");
        Assert.Contains(events, e => e.Item2 == "injury");

        var steady = EventDiffs.ColonistEvents(120, State(("Human1", "Smith", true, "Berserk", 3)), now);
        Assert.Empty(steady);

        var calmed = EventDiffs.ColonistEvents(140, State(("Human1", "Smith", true, "Berserk", 3)), new[] { Now("Human1", "Smith", downed: true) });
        Assert.Equal("mental_break_ended", calmed.Single().Item2);
    }

    [Fact]
    public void BrandNewColonistProducesNoEvents()
    {
        var before = State();
        var events = EventDiffs.ColonistEvents(100, before, new[] { Now("Human1", "Smith", injuries: 4) });
        Assert.Empty(events);
    }

    [Fact]
    public void ManhunterFiresBothKindsAndKnownRaiderOnlyNewHostile()
    {
        var before = new List<string> { "Human9" };
        var now = new List<(string Id, string Label, string Why)>
        {
            ("Human9", "Wasp", "faction"),
            ("Muffalo1", "Muffalo", "manhunter"),
        };
        var events = EventDiffs.HostileEvents(100, before, now);
        Assert.Equal(2, events.Count);
        Assert.Contains(events, e => e.Item2 == "new_hostile" && e.Item4 == "Muffalo1");
        Assert.Contains(events, e => e.Item2 == "mental_break" && e.Item4 == "Muffalo1");
        Assert.DoesNotContain(events, e => e.Item4 == "Human9" && e.Item2 == "mental_break");
    }

    [Fact]
    public void FireEventFiresOnlyWhenCellsGrow()
    {
        Assert.Null(EventDiffs.FireEvent(100, 3, 3));
        var (tick, kind, text) = EventDiffs.FireEvent(100, 3, 5).GetValueOrDefault();
        Assert.Equal(100, tick);
        Assert.Equal("fire", kind);
        Assert.Contains("2 new fire cell", text);
    }
}
