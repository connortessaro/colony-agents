using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class AllowedAreaTests
    {
        private static readonly AreaReading Home = new AreaReading("Home", 400, IsHome: true);
        private static readonly AreaReading Indoors = new AreaReading("Indoors", 60, IsHome: false);
        private static readonly AreaReading Empty = new AreaReading("Area 1", 0, IsHome: false);
        private static readonly AreaReading[] Areas = { Home, Indoors, Empty };

        private static AreaReading[] TenAllowedAreas() =>
            Enumerable.Range(1, AreaRules.MostAllowedAreas).Select(index => new AreaReading("Area " + index, 5, false)).Append(Home).ToArray();

        [Fact]
        public void AToolCallAddsARectangleToANamedArea()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("allowed_area", @"{""x"":10,""z"":11,""x2"":20,""z2"":16,""area"":""Indoors""}"), ToolSets.Overseer, out ColonistAction? action, out _));
            Assert.Equal(new AddToAllowedArea("Indoors", 10, 11, 20, 16), action);
        }

        [Fact]
        public void AToolCallRestrictsAColonistToAnArea()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("restrict", @"{""colonist"":""all"",""area"":""Indoors""}"), ToolSets.Overseer, out ColonistAction? action, out _));
            Assert.Equal(new RestrictColonist("all", "Indoors"), action);
        }

        [Fact]
        public void TheHotkeyLinesReadTheSameOrder()
        {
            Assert.True(ActionText.TryParse("allowed_area 10 11 20 16 Area 1", out ColonistAction? add, out _));
            Assert.Equal(new AddToAllowedArea("Area 1", 10, 11, 20, 16), add);
            Assert.True(ActionText.TryParse(add.Line, out ColonistAction? addAgain, out _));
            Assert.Equal(add, addAgain);

            Assert.True(ActionText.TryParse("restrict Ana Area 1", out ColonistAction? restrict, out _));
            Assert.Equal(new RestrictColonist("Ana", "Area 1"), restrict);
            Assert.True(ActionText.TryParse(restrict.Line, out ColonistAction? restrictAgain, out _));
            Assert.Equal(restrict, restrictAgain);
        }

        [Fact]
        public void CellsGoToTheAreaOfThatNameIncludingHome()
        {
            Assert.Equal("Indoors", Assert.IsType<ExistingArea>(AreaRules.PickForCells("indoors", Areas)).Label);
            Assert.Equal("Home", Assert.IsType<ExistingArea>(AreaRules.PickForCells("home", Areas)).Label);
        }

        [Fact]
        public void AnUnknownNameMakesANewArea()
        {
            Assert.Equal("Shelter", Assert.IsType<NewArea>(AreaRules.PickForCells("Shelter", Areas)).Label);
        }

        [Fact]
        public void ANewAreaIsRefusedAtTheGamesLimitAndTheAreasAreNamed()
        {
            string reason = Assert.IsType<AreaRefused>(AreaRules.PickForCells("Shelter", TenAllowedAreas())).Reason;

            Assert.Contains("10", reason);
            Assert.Contains("Area 3", reason);
        }

        [Fact]
        public void TheHomeAreaDoesNotCountTowardTheLimit()
        {
            AreaReading[] nineAndHome = TenAllowedAreas().Skip(1).ToArray();

            Assert.IsType<NewArea>(AreaRules.PickForCells("Shelter", nineAndHome));
        }

        [Fact]
        public void AnywhereLiftsTheRestriction()
        {
            Assert.IsType<NoRestriction>(AreaRules.PickForRestriction("anywhere", Areas));
            Assert.IsType<NoRestriction>(AreaRules.PickForRestriction("none", Areas));
        }

        [Fact]
        public void ARestrictionNamesAnExistingAreaIncludingHome()
        {
            Assert.Equal("Indoors", Assert.IsType<ExistingArea>(AreaRules.PickForRestriction("Indoors", Areas)).Label);
            Assert.Equal("Home", Assert.IsType<ExistingArea>(AreaRules.PickForRestriction("home", Areas)).Label);
        }

        [Fact]
        public void ARestrictionToAnUnknownAreaIsRefusedNamingTheAreas()
        {
            string reason = Assert.IsType<AreaRefused>(AreaRules.PickForRestriction("Bunker", Areas)).Reason;

            Assert.Contains("Bunker", reason);
            Assert.Contains("Indoors", reason);
            Assert.Contains("Home", reason);
        }

        [Fact]
        public void ARestrictionToAnEmptyAreaIsRefused()
        {
            string reason = Assert.IsType<AreaRefused>(AreaRules.PickForRestriction("Area 1", Areas)).Reason;

            Assert.Contains("Area 1", reason);
            Assert.Contains("allowed_area", reason);
        }

        [Fact]
        public void TheDoneTextsNameTheAreaColonistsAndCells()
        {
            string added = AreaRules.CellsAdded("Indoors", added: 66, total: 126, made: true);
            Assert.Contains("Indoors", added);
            Assert.Contains("66", added);
            Assert.Contains("126", added);

            string restricted = AreaRules.Restricted(new[] { "Ana", "Bo" }, Indoors);
            Assert.Contains("Ana", restricted);
            Assert.Contains("Bo", restricted);
            Assert.Contains("Indoors", restricted);

            string lifted = AreaRules.Lifted(new[] { "Ana" });
            Assert.Contains("Ana", lifted);
            Assert.Contains("anywhere", lifted);
        }

        [Fact]
        public void TheSectionListsAreasWithCellsAndWhoIsRestricted()
        {
            var facts = new RoutineFacts(
                new[] { new ColonistRoutine("Ana", ScheduleRules.Default, "Indoors"), new ColonistRoutine("Bo", ScheduleRules.Default, null) },
                Areas);

            string section = SchedulesAndAreasText.Section(facts);

            Assert.Contains("Indoors", section);
            Assert.Contains("60", section);
            Assert.Contains("Area 1", section);
            Assert.Contains("Indoors", section.Split('\n').Single(line => line.Contains("Ana")));
            Assert.DoesNotContain("Bo", section);
        }

        [Fact]
        public void TheSectionSaysHowManyOfTheTenAllowedAreasAreUsed()
        {
            string section = SchedulesAndAreasText.Section(new RoutineFacts(new List<ColonistRoutine>(), Areas));

            Assert.Contains("2 of 10", section);
        }

        [Fact]
        public void TheOverseerMessageCarriesSchedulesAndAreas()
        {
            var facts = new OverseerFacts(new OverseenColonist[0], new ColonyFacts(), 0, 0)
            {
                Routines = new RoutineFacts(new[] { new ColonistRoutine("Ana", ScheduleRules.Default, "Indoors") }, Areas),
            };

            string message = OverseerText.UserMessage(facts, new OverseerMemory("", new DecisionNote[0]));

            Assert.Contains("Indoors", message.Split('\n').Single(line => line.Contains("Ana")));
        }
    }
}
