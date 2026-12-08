using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class TameToolTests
    {
        private static readonly Handler Anna = new Handler("Anna", 6) { HandlingOn = true };
        private static readonly Handler Bob = new Handler("Bob", 2);

        private static OtherAnimal Muffalo(int x, int z) => new OtherAnimal("muffalo", x, z) { Wildness = 0.75f, SkillNeeded = 4, ManhunterChance = 0.05f };

        [Fact]
        public void AToolCallTamesByKindOrByCell()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("tame", @"{""label"":""muffalo""}"), ToolSets.Overseer, out ColonistAction? byKind, out _));
            Assert.Equal(new TameAnimal(new PawnNamed("muffalo")), byKind);
            Assert.True(ToolCallAction.TryMake(new ToolCall("tame", @"{""x"":60,""z"":40}"), ToolSets.Overseer, out ColonistAction? byCell, out _));
            Assert.Equal(new TameAnimal(new PawnAtCell(60, 40)), byCell);
            Assert.False(ToolCallAction.TryMake(new ToolCall("tame", @"{}"), ToolSets.Overseer, out _, out _));
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrder()
        {
            Assert.True(ActionText.TryParse("tame muffalo", out ColonistAction? byKind, out _));
            Assert.Equal(new TameAnimal(new PawnNamed("muffalo")), byKind);
            Assert.True(ActionText.TryParse("tame 60 40", out ColonistAction? byCell, out _));
            Assert.Equal(new TameAnimal(new PawnAtCell(60, 40)), byCell);
            Assert.True(ActionText.TryParse(byCell.Line, out ColonistAction? again, out _));
            Assert.Equal(byCell, again);
        }

        [Fact]
        public void ByKindTheNearestTameableAnimalNotYetMarkedIsPicked()
        {
            OtherAnimal[] nearestFirst = { Muffalo(50, 50) with { MarkedToTame = true }, new OtherAnimal("boomalope", 51, 51) { Wildness = 0.25f }, Muffalo(60, 60), Muffalo(70, 70) };

            Assert.True(AnimalRules.TryPickToTame(new PawnNamed("Muffalo"), nearestFirst, out int index, out _));
            Assert.Equal(2, index);
        }

        [Fact]
        public void ByCellTheAnimalNearestThatCellIsPicked()
        {
            OtherAnimal[] nearestFirst = { Muffalo(50, 50), new OtherAnimal("boomalope", 58, 41) { Wildness = 0.25f }, Muffalo(61, 40) };

            Assert.True(AnimalRules.TryPickToTame(new PawnAtCell(60, 40), nearestFirst, out int index, out _));
            Assert.Equal(2, index);
            Assert.False(AnimalRules.TryPickToTame(new PawnAtCell(10, 10), nearestFirst, out _, out string refusal));
            Assert.Contains("(10,10)", refusal);
        }

        [Fact]
        public void AKindNotOnTheMapIsRefusedNamingTheKindsThatCanBeTamed()
        {
            OtherAnimal[] nearestFirst = { Muffalo(50, 50), new OtherAnimal("thrumbo", 51, 51) { Wildness = 1f } };

            Assert.False(AnimalRules.TryPickToTame(new PawnNamed("alpaca"), nearestFirst, out _, out string refusal));
            Assert.Contains("alpaca", refusal);
            Assert.Contains("muffalo", refusal);
            Assert.DoesNotContain("thrumbo", refusal);
        }

        [Fact]
        public void AnAnimalThatCannotBeTamedIsRefusedWithTheCause()
        {
            string tooWild = AnimalRules.WhyNotTame(new OtherAnimal("thrumbo", 51, 51) { Wildness = 1f })!;
            string owned = AnimalRules.WhyNotTame(new OtherAnimal("husky", 51, 51) { Faction = "Rough Pirates" })!;
            string sick = AnimalRules.WhyNotTame(new OtherAnimal("muffalo", 51, 51) { Scaria = true })!;
            string marked = AnimalRules.WhyNotTame(Muffalo(50, 50) with { MarkedToTame = true })!;
            string raging = AnimalRules.WhyNotTame(Muffalo(50, 50) with { Manhunter = true })!;

            Assert.Contains("wild", tooWild);
            Assert.Contains("100%", tooWild);
            Assert.Contains("Rough Pirates", owned);
            Assert.Contains("scaria", sick);
            Assert.Contains("already", marked);
            Assert.Contains("manhunter", raging);
            Assert.Null(AnimalRules.WhyNotTame(Muffalo(50, 50)));
        }

        [Fact]
        public void TamingNeedsAColonistOnHandlingWorkWithEnoughAnimalsSkill()
        {
            string nobodyOn = AnimalRules.WhyNotTamer(Muffalo(50, 50), new[] { Bob with { AnimalsSkill = 8 } })!;
            string tooLow = AnimalRules.WhyNotTamer(Muffalo(50, 50), new[] { Bob with { HandlingOn = true } })!;
            string nobodyCan = AnimalRules.WhyNotTamer(Muffalo(50, 50), new[] { Bob with { CannotDoHandling = true } })!;

            Assert.Contains("Handling", nobodyOn);
            Assert.Contains("Bob", nobodyOn);
            Assert.Contains("set_work", nobodyOn);
            Assert.Contains("4", tooLow);
            Assert.Contains("Bob", tooLow);
            Assert.Contains("2", tooLow);
            Assert.Contains("Handling", nobodyCan);
            Assert.DoesNotContain("set_work", nobodyCan);
            Assert.Null(AnimalRules.WhyNotTamer(Muffalo(50, 50), new[] { Anna, Bob }));
        }

        [Fact]
        public void AMarkedAnimalNamesItsCellAndTheChanceAFailedTryTurnsItManhunter()
        {
            Done done = AnimalRules.MarkedToTame(Muffalo(60, 40));
            Done safe = AnimalRules.MarkedToTame(Muffalo(60, 40) with { ManhunterChance = 0f });

            Assert.Contains("muffalo", done.Description);
            Assert.Contains("(60,40)", done.Description);
            Assert.Contains("5%", done.Description);
            Assert.Contains("manhunter", done.Description);
            Assert.DoesNotContain("manhunter", safe.Description);
        }
    }
}
