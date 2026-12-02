using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using Xunit;

public class EventStoreTests
{
    [Fact]
    public void AddsInOrderWithMonotonicSequence()
    {
        var store = new EventStore();
        store.Add(100, "letter", "Raid: one pirate");
        store.Add(120, "downed", "Wasp is downed", "Human105790");
        store.Add(140, "combat", "trap stabbed a leg");

        var (events, missed) = store.Since(0, null, null, 100);
        Assert.Equal(new long[] { 1, 2, 3 }, events.Select(e => e.Seq));
        Assert.Equal(0, missed);
        Assert.Equal(3, store.LastSeq);
    }

    [Fact]
    public void SinceIsExclusiveAndMissedCountsDroppedEvents()
    {
        var store = new EventStore();
        for (long seq = 1; seq <= 10; seq++)
        {
            store.Add(seq * 10, "letter", "letter " + seq);
        }
        var (events, missed) = store.Since(8, null, null, 100);
        Assert.Equal(new long[] { 9, 10 }, events.Select(e => e.Seq));
        Assert.Equal(0, missed);

        // event 9 forced event 1 out of the 10-slot history in a tiny store;
        // here nothing fell out yet, so asking for before the oldest reports 0
        var (old, missedOld) = store.Since(0, null, null, 100);
        Assert.Equal(10, old.Count);
        Assert.Equal(0, missedOld);
    }

    [Fact]
    public void MissedCountsEventsThatFellOutOfTheRing()
    {
        var store = new EventStore();
        var first = store.Add(1, "letter", "first");
        long firstSeq = first!.Seq;
        for (int i = 0; i < 5010; i++)
        {
            store.Add(10 + i, "letter", "filler " + i);
        }
        var (_, missed) = store.Since(firstSeq, null, null, 100);
        Assert.Equal(10, missed); // 5010 later events, 5000 kept
    }

    [Fact]
    public void FiltersByKindAndPawn()
    {
        var store = new EventStore();
        store.Add(10, "combat", "shot fired", "Human1");
        store.Add(11, "downed", "raider downed", "Human2");
        store.Add(12, "combat", "second shot", "Human1");
        store.Add(13, "fire", "kitchen on fire");

        var combat = store.Since(0, new[] { "combat" }, null, 100).Events;
        Assert.Equal(new long[] { 1, 3 }, combat.Select(e => e.Seq));

        var human2 = store.Since(0, null, "Human2", 100).Events;
        Assert.Equal("raider downed", human2.Single().Text);
    }

    [Fact]
    public void SupressesDuplicateOfNewestEvent()
    {
        var store = new EventStore();
        store.Add(10, "combat", "same line");
        var duplicate = store.Add(11, "combat", "same line");
        Assert.Null(duplicate);
        Assert.Equal(1, store.LastSeq);
    }

    [Fact]
    public void LimitCapsTheReply()
    {
        var store = new EventStore();
        for (int i = 0; i < 30; i++)
        {
            store.Add(i, "letter", "letter " + i);
        }
        var (events, _) = store.Since(0, null, null, 5);
        Assert.Equal(5, events.Count);
    }

    [Fact]
    public void ToJsonCarriesPawnIdOnlyWhenSet()
    {
        var with = new BridgeEvent { Seq = 7, Tick = 10, Kind = "downed", Text = "downed", PawnId = "Human1" }.ToJson();
        var without = new BridgeEvent { Seq = 8, Tick = 11, Kind = "letter", Text = "letter" }.ToJson();
        Assert.Equal("Human1", with.Get("pawnId")?.AsText);
        Assert.Null(without.Get("pawnId"));
        Assert.Equal("downed", with.Get("kind")!.AsText);
    }

}
