using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using Xunit;
using static World;

public class StopRuleTests
{
    [Fact]
    public void HostileCountUpFiresWhenAManhunterJoinsARaider()
    {
        StopRule rule = Rule("hostile_count_up");
        Assert.Null(rule.Begin(At(0, Raider("Wasp"))));

        Assert.Null(rule.Check(At(1, Raider("Wasp"))));
        Assert.Null(rule.Check(At(2, Raider("Wasp"))));
        Json fired = rule.Check(At(3, Raider("Wasp"), Manhunter("Muffalo1234")))!;

        Assert.Equal(1, fired.Get("hostilesBefore")!.AsNumber);
        Assert.Equal(2, fired.Get("hostilesNow")!.AsNumber);
        Assert.Equal("Muffalo1234", fired.Get("new")!.Items.Single().TextOrNull("id"));
        Assert.Equal("manhunter", fired.Get("new")!.Items.Single().TextOrNull("why"));
    }

    [Fact]
    public void HostileCountUpFiresAtOnceWhenTheCountGoesFromTwoToThree()
    {
        StopRule rule = Rule("hostile_count_up");
        rule.Begin(At(0, Raider("Wasp"), Raider("Hornet")));

        Json fired = rule.Check(At(1, Raider("Wasp"), Raider("Hornet"), Manhunter("Muffalo1234")))!;

        Assert.Equal(2, fired.Get("hostilesBefore")!.AsNumber);
        Assert.Equal(3, fired.Get("hostilesNow")!.AsNumber);
    }

    [Fact]
    public void HostileCountUpIgnoresHostilesThatWereThereAtTheStart()
    {
        StopRule rule = Rule("hostile_count_up");
        rule.Begin(At(0, Raider("Wasp"), Raider("Hornet")));

        Assert.Null(rule.Check(At(1, Raider("Wasp"), Raider("Hornet"))));
        Assert.Null(rule.Check(At(2, Raider("Wasp"))));
    }

    [Fact]
    public void HostileCountUpFiresWhenTheCountRisesAgainAfterADrop()
    {
        StopRule rule = Rule("hostile_count_up");
        rule.Begin(At(0, Raider("Wasp")));

        Assert.Null(rule.Check(At(1, Raider("Wasp", downed: true))));
        Assert.NotNull(rule.Check(At(2, Raider("Wasp", downed: true), Raider("Hornet"))));
    }

    [Fact]
    public void HostileCountUpDoesNotCountDownedHostiles()
    {
        StopRule rule = Rule("hostile_count_up");
        rule.Begin(At(0, Raider("Wasp")));

        Assert.Null(rule.Check(At(1, Raider("Wasp"), Raider("Hornet", downed: true))));
    }

    [Fact]
    public void HostileWithinFiresOnlyForAHostileThatComesClose()
    {
        StopRule rule = Rule("hostile_within", "{\"cells\":15}");
        string? already = rule.Begin(At(0, Raider("Wasp", x: 112), Raider("Hornet", x: 140)));

        Assert.Equal("Wasp was 12 cells from Smith.", already);
        Assert.Null(rule.Check(At(1, Raider("Wasp", x: 111), Raider("Hornet", x: 116))));
        Json fired = rule.Check(At(2, Raider("Wasp", x: 111), Raider("Hornet", x: 115)))!;

        Assert.Equal("Hornet", fired.Get("hostile")!.TextOrNull("id"));
        Assert.Equal(15, fired.Get("hostile")!.Get("nearestColonist")!.Get("cells")!.AsNumber);
    }

    [Fact]
    public void HostileWithinFiresAgainWhenAHostileLeavesAndComesBack()
    {
        StopRule rule = Rule("hostile_within", "{\"cells\":15}");
        rule.Begin(At(0, Raider("Wasp", x: 110)));

        Assert.Null(rule.Check(At(1, Raider("Wasp", x: 130))));
        Assert.NotNull(rule.Check(At(2, Raider("Wasp", x: 110))));
    }

    [Fact]
    public void ColonistInjuredFiresOnANewInjury()
    {
        StopRule rule = Rule("colonist_injured");
        rule.Begin(At(0, new[] { Colonist("Smith", injuries: Injury(5, 3)) }));

        Assert.Null(rule.Check(At(1, new[] { Colonist("Smith", injuries: Injury(5, 2.9)) })));
        Json fired = rule.Check(At(2, new[] { Colonist("Smith", injuries: new[] { Injury(5, 2.9), Injury(6, 4) }) }))!;

        Assert.True(fired.Get("injury")!.Get("new")!.AsBool);
        Assert.Equal("HumanSmith", fired.Get("colonist")!.TextOrNull("id"));
    }

    [Fact]
    public void ColonistInjuredFiresWhenAnInjuryMergesAndGrows()
    {
        StopRule rule = Rule("colonist_injured");
        rule.Begin(At(0, new[] { Colonist("Smith", injuries: Injury(5, 3)) }));

        Json fired = rule.Check(At(1, new[] { Colonist("Smith", injuries: Injury(5, 7)) }))!;

        Assert.False(fired.Get("injury")!.Get("new")!.AsBool);
    }

    [Fact]
    public void ColonistInjuredSkipsInjuriesBelowTheMinimumSeverity()
    {
        StopRule rule = Rule("colonist_injured", "{\"minSeverity\":5}");
        rule.Begin(At(0, new[] { Colonist("Smith") }));

        Assert.Null(rule.Check(At(1, new[] { Colonist("Smith", injuries: Injury(5, 2)) })));
        Assert.NotNull(rule.Check(At(2, new[] { Colonist("Smith", injuries: new[] { Injury(5, 2), Injury(6, 6) }) })));
    }

    [Fact]
    public void ColonistDownedFiresOnTheEdgeAndListsHelpers()
    {
        StopRule rule = Rule("colonist_downed");
        Assert.Null(rule.Begin(At(0, new[] { Colonist("Ingrid", x: 121, z: 107), Colonist("Smith", x: 121, z: 111) })));

        Json fired = rule.Check(At(1, new[] { Colonist("Ingrid", x: 121, z: 107, downed: true, ticksUntilBleedOut: 7750), Colonist("Smith", x: 121, z: 111) }))!;

        Assert.Equal(3.1, fired.Get("colonist")!.Get("hoursToBleedOut")!.AsNumber);
        Assert.Equal(4, fired.Get("helpers")!.Items.Single().Get("cells")!.AsNumber);
    }

    [Fact]
    public void ColonistDownedAtTheStartIsAlreadyTrueAndDoesNotFire()
    {
        StopRule rule = Rule("colonist_downed");

        Assert.Equal("Ingrid was downed at the start.", rule.Begin(At(0, new[] { Colonist("Ingrid", downed: true) })));
        Assert.Null(rule.Check(At(1, new[] { Colonist("Ingrid", downed: true) })));
    }

    [Fact]
    public void MentalBreakFiresForAColonistAndForAManhunterAnimal()
    {
        StopRule colonistRule = Rule("mental_break");
        colonistRule.Begin(At(0, new[] { Colonist("Smith") }));
        Json broke = colonistRule.Check(At(1, new[] { Colonist("Smith", mentalState: "Sad wander") }))!;
        Assert.Equal("Sad wander", broke.Get("pawn")!.TextOrNull("mentalState"));

        StopRule animalRule = Rule("mental_break");
        animalRule.Begin(At(0, Raider("Wasp")));
        Json turned = animalRule.Check(At(1, Raider("Wasp"), Manhunter("Muffalo1234")))!;
        Assert.Equal("Muffalo1234", turned.Get("pawn")!.TextOrNull("id"));
    }

    [Fact]
    public void FireNearColonistFiresForANewFireByABed()
    {
        StopRule rule = Rule("fire_near_colonist", "{\"cells\":12}");
        Observation start = At(0, new[] { Colonist("Smith", x: 10, z: 10) });
        start.Fires!.Add(new SpotSeen { Id = "Fire1", X = 100, Z = 100 });
        start.Beds!.Add(new SpotSeen { Id = "Bed1", Label = "bed", X = 50, Z = 50 });
        Assert.Null(rule.Begin(start));

        Observation later = At(60, new[] { Colonist("Smith", x: 10, z: 10) });
        later.Fires!.Add(new SpotSeen { Id = "Fire1", X = 100, Z = 100 });
        later.Fires.Add(new SpotSeen { Id = "Fire2", X = 55, Z = 50 });
        later.Beds!.Add(new SpotSeen { Id = "Bed1", Label = "bed", X = 50, Z = 50 });
        Json fired = rule.Check(later)!;

        Assert.Equal("Fire2", fired.Get("fire")!.TextOrNull("id"));
        Assert.Equal("bed", fired.Get("near")!.TextOrNull("kind"));
    }

    [Fact]
    public void FireNearColonistWaitsWhenFiresWereNotRead()
    {
        StopRule rule = Rule("fire_near_colonist", "{\"cells\":12}");
        rule.Begin(At(0, new[] { Colonist("Smith") }));
        Observation tick = At(1, new[] { Colonist("Smith") });
        tick.Fires = null;

        Assert.Null(rule.Check(tick));
    }

    [Fact]
    public void BleedOutUnderFiresWhenTheTimeDropsBelowTheLimit()
    {
        StopRule rule = Rule("bleed_out_under", "{\"hours\":8}");
        rule.Begin(At(0, new[] { Colonist("Smith", ticksUntilBleedOut: 25000) }));

        Assert.Null(rule.Check(At(60, new[] { Colonist("Smith", ticksUntilBleedOut: 20001) })));
        Json fired = rule.Check(At(120, new[] { Colonist("Smith", ticksUntilBleedOut: 19900) }))!;

        Assert.Equal(8, fired.Get("colonist")!.Get("hoursToBleedOut")!.AsNumber);
    }

    [Fact]
    public void FoodRunwayUnderFiresOnTheEdge()
    {
        StopRule rule = Rule("food_runway_under", "{\"days\":2}");
        Observation start = At(0, new[] { Colonist("Smith") });
        start.Food = new FoodSeen { Nutrition = 7, Eaters = 2 };
        Assert.Null(rule.Begin(start));

        Observation later = At(250, new[] { Colonist("Smith") });
        later.Food = new FoodSeen { Nutrition = 6, Eaters = 2 };
        Json fired = rule.Check(later)!;

        Assert.Equal(1.9, fired.Get("runwayDays")!.AsNumber);
    }

    [Fact]
    public void FightOverFiresWhenTheLastHostileFalls()
    {
        StopRule rule = Rule("fight_over");
        Assert.Null(rule.Begin(At(0, Raider("Wasp"))));

        Json fired = rule.Check(At(1, Raider("Wasp", downed: true)))!;

        Assert.Equal("Wasp", fired.Get("downedHostiles")!.Items.Single().TextOrNull("id"));
    }

    [Fact]
    public void FightOverWithNoHostileIsAlreadyTrue()
    {
        StopRule rule = Rule("fight_over");

        Assert.NotNull(rule.Begin(At(0)));
        Assert.Null(rule.Check(At(1)));
    }

    [Fact]
    public void JobDoneFiresWhenTheJobChanges()
    {
        StopRule rule = Rule("job_done", "{\"pawnId\":\"HumanSmith\"}");
        Observation start = At(0, new[] { Colonist("Smith", jobId: 41) });
        Assert.Null(rule.Refuse(start));
        Assert.Null(rule.Begin(start));

        Assert.Null(rule.Check(At(1, new[] { Colonist("Smith", jobId: 41) })));
        Json fired = rule.Check(At(2, new[] { Colonist("Smith", jobId: 42) }))!;

        Assert.Equal("job 41", fired.TextOrNull("jobBefore"));
        Assert.Equal("job 42", fired.TextOrNull("jobNow"));
    }

    [Fact]
    public void JobDoneRefusesAnUnknownPawn()
    {
        Refusal refusal = Rule("job_done", "{\"pawnId\":\"Human1\"}").Refuse(At(0))!;

        Assert.Equal(RefusalCode.NotFound, refusal.Code);
    }

    [Fact]
    public void LetterFiresForANewLetter()
    {
        StopRule rule = Rule("letter");
        LetterSeen old = new LetterSeen { Id = 3, Label = "Old" };
        rule.Begin(At(0, new[] { Colonist("Smith") }, letters: new[] { old }));

        Json fired = rule.Check(At(1, new[] { Colonist("Smith") }, letters: new[] { old, new LetterSeen { Id = 4, Label = "Raid" } }))!;

        Assert.Equal("Raid", fired.Get("letter")!.TextOrNull("label"));
    }

    [Fact]
    public void TheDefaultListMatchesTheSpecTable()
    {
        List<string> defaults = StopKinds.DefaultList().Select(rule => rule.Kind.Name).ToList();

        Assert.Equal(
            new[] { "hostile_count_up", "hostile_within", "colonist_injured", "colonist_downed", "mental_break", "fire_near_colonist", "bleed_out_under", "food_runway_under", "letter" },
            defaults);
        Assert.Equal(30, StopKinds.Named("hostile_within").DefaultArguments!.Get("cells")!.AsNumber);
        Assert.Equal(12, StopKinds.Named("fire_near_colonist").DefaultArguments!.Get("cells")!.AsNumber);
        Assert.Equal(8, StopKinds.Named("bleed_out_under").DefaultArguments!.Get("hours")!.AsNumber);
        Assert.Equal(2, StopKinds.Named("food_runway_under").DefaultArguments!.Get("days")!.AsNumber);
    }
}
