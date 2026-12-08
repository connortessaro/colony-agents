using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class UndoTests
    {
        private static readonly CellRectangle OneCell = new CellRectangle(10, 12, 10, 12);
        private static readonly CellRectangle Rectangle = new CellRectangle(10, 12, 14, 16);

        private static ColonistAction FromCall(string tool, string json)
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall(tool, json), ToolSets.Overseer, out ColonistAction? action, out string error), error);
            return action!;
        }

        private static ColonistAction FromLine(string line)
        {
            Assert.True(ActionText.TryParse(line, out ColonistAction? action, out string error), error);
            Assert.True(ActionText.TryParse(action!.Line, out ColonistAction? again, out _));
            Assert.Equal(action, again);
            return action;
        }

        private static StandingBuilding Wall(DeconstructCheck check, int x = 10, int z = 12, string reason = "") =>
            new StandingBuilding("wood wall", x, z, check, reason);

        [Fact]
        public void TheUndoToolsTakeOneCellOrARectangle()
        {
            Assert.Equal(new DeconstructBuildings(OneCell), FromCall("deconstruct", @"{""x"":10,""z"":12,""thought"":""t""}"));
            Assert.Equal(new DeconstructBuildings(Rectangle), FromCall("deconstruct", @"{""x"":10,""z"":12,""x2"":14,""z2"":16}"));
            Assert.Equal(new CancelPlans(Rectangle), FromLine("cancel 10 12 14 16"));
            Assert.Equal(new Unmark(OneCell), FromLine("unmark 10 12"));
            Assert.Equal(new DeconstructBuildings(Rectangle), FromLine("deconstruct 10 12 14 16"));
        }

        [Fact]
        public void HalfARectangleCornerIsWrong()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("unmark", @"{""x"":10,""z"":12,""x2"":14}"), ToolSets.Overseer, out _, out _));
            Assert.False(ActionText.TryParse("cancel 10 12 14", out _, out _));
        }

        [Fact]
        public void TheOverseerKnowsHowToUndoAMistake()
        {
            Assert.Contains("cancel", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("unmark", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("deconstruct", OverseerText.SystemFor(ToolSets.Overseer));
        }

        [Fact]
        public void DeleteAreaNamesTheArea()
        {
            Assert.Equal(new DeleteArea("Area 1"), FromLine("delete_area Area 1"));
        }

        [Fact]
        public void OneCellMarksTheTopBuildingTheGameAllows()
        {
            var plan = Assert.IsType<BuildingsToDeconstruct>(DeconstructRules.Plan(OneCell, new[]
            {
                Wall(DeconstructCheck.Allowed),
                new StandingBuilding("power conduit", 10, 12, DeconstructCheck.Allowed),
            }));

            Assert.Equal("wood wall", Assert.Single(plan.Buildings).Label);
            Assert.Contains("wood wall", plan.Done);
            Assert.Contains("(10,12)", plan.Done);
        }

        [Fact]
        public void NaturalRockIsRefusedPointingAtMining()
        {
            string reason = Assert.IsType<DeconstructRefused>(DeconstructRules.Plan(OneCell, new[]
            {
                new StandingBuilding("granite", 10, 12, DeconstructCheck.NaturalRock),
            })).Reason;

            Assert.Contains("granite", reason);
            Assert.Contains("natural rock", reason);
            Assert.Contains("designate mine", reason);
        }

        [Fact]
        public void TheGamesOwnReasonIsPassedOn()
        {
            string reason = Assert.IsType<DeconstructRefused>(DeconstructRules.Plan(OneCell, new[]
            {
                new StandingBuilding("ancient wall", 10, 12, DeconstructCheck.GameRefuses, "Must be attacked to destroy."),
            })).Reason;

            Assert.Contains("ancient wall", reason);
            Assert.Contains("Must be attacked to destroy", reason);
        }

        [Fact]
        public void AnEmptyCellPointsAtCancel()
        {
            string reason = Assert.IsType<DeconstructRefused>(DeconstructRules.Plan(OneCell, new StandingBuilding[0])).Reason;

            Assert.Contains("(10,12)", reason);
            Assert.Contains("cancel", reason);
        }

        [Fact]
        public void AnAlreadyMarkedBuildingIsRefused()
        {
            string reason = Assert.IsType<DeconstructRefused>(DeconstructRules.Plan(OneCell, new[] { Wall(DeconstructCheck.AlreadyMarked) })).Reason;

            Assert.Contains("already", reason);
        }

        [Fact]
        public void ARectangleMarksEveryAllowedBuildingAndCountsThemByLabel()
        {
            var plan = Assert.IsType<BuildingsToDeconstruct>(DeconstructRules.Plan(Rectangle, new[]
            {
                Wall(DeconstructCheck.Allowed, 10, 12),
                Wall(DeconstructCheck.Allowed, 11, 12),
                Wall(DeconstructCheck.Allowed, 12, 12),
                new StandingBuilding("door", 13, 12, DeconstructCheck.Allowed),
                Wall(DeconstructCheck.AlreadyMarked, 14, 12),
                new StandingBuilding("ancient wall", 14, 16, DeconstructCheck.GameRefuses),
            }));

            Assert.Equal(4, plan.Buildings.Count);
            Assert.Contains("4", plan.Done);
            Assert.Contains("wood wall x3", plan.Done);
            Assert.Contains("door", plan.Done);
        }

        [Fact]
        public void ARectangleWithTooManyBuildingsIsRefusedWithTheCountAndTheCap()
        {
            StandingBuilding[] many = Enumerable.Range(0, DeconstructRules.MostBuildingsAtOnce + 1).Select(index => Wall(DeconstructCheck.Allowed, 10 + index % 5, 12 + index / 5)).ToArray();

            string reason = Assert.IsType<DeconstructRefused>(DeconstructRules.Plan(Rectangle, many)).Reason;

            Assert.Contains((DeconstructRules.MostBuildingsAtOnce + 1).ToString(), reason);
            Assert.Contains(DeconstructRules.MostBuildingsAtOnce.ToString(), reason);
        }

        [Fact]
        public void ARectangleWithNothingToMarkIsRefused()
        {
            Assert.IsType<DeconstructRefused>(DeconstructRules.Plan(Rectangle, new[] { Wall(DeconstructCheck.AlreadyMarked) }));
            Assert.IsType<DeconstructRefused>(DeconstructRules.Plan(Rectangle, new StandingBuilding[0]));
        }

        [Fact]
        public void CancelCountsBlueprintsAndFramesByLabel()
        {
            string done = Assert.IsType<Done>(UndoRules.Cancelled(Rectangle, new[]
            {
                new PlannedBuilding("wood wall", IsFrame: false),
                new PlannedBuilding("wood wall", IsFrame: false),
                new PlannedBuilding("door", IsFrame: true),
            })).Description;

            Assert.Contains("wood wall x2", done);
            Assert.Contains("door", done);
            Assert.Contains("(10,12)", done);
            Assert.Contains("(14,16)", done);
        }

        [Fact]
        public void CancelWithNothingPlannedIsRefused()
        {
            string reason = Assert.IsType<Refused>(UndoRules.Cancelled(OneCell, new PlannedBuilding[0])).Reason;

            Assert.Contains("(10,12)", reason);
        }

        [Fact]
        public void UnmarkCountsTheRemovedMarksByWork()
        {
            string done = Assert.IsType<Done>(UndoRules.Unmarked(Rectangle, new[] { "Mine", "MineVein", "HarvestPlant", "Deconstruct", "Hunt" })).Description;

            Assert.Contains("5", done);
            Assert.Contains("mine x2", done);
            Assert.Contains("deconstruct", done);
            Assert.Contains("hunt", done);
        }

        [Fact]
        public void UnmarkWithNoMarksIsRefused()
        {
            Assert.IsType<Refused>(UndoRules.Unmarked(OneCell, new string[0]));
        }

        [Fact]
        public void DeletingTheHomeAreaIsRefused()
        {
            var areas = new[] { new AreaReading("Home", 400, IsHome: true), new AreaReading("Indoors", 60, IsHome: false) };

            Assert.IsType<AreaRefused>(AreaRules.PickToDelete("home", areas));
            Assert.Equal("Indoors", Assert.IsType<ExistingArea>(AreaRules.PickToDelete("indoors", areas)).Label);
            string unknown = Assert.IsType<AreaRefused>(AreaRules.PickToDelete("Bunker", areas)).Reason;
            Assert.Contains("Indoors", unknown);
        }

        [Fact]
        public void DeletedNamesTheAreaAndTheColonistsLetGo()
        {
            string done = AreaRules.Deleted("Indoors", new[] { "Ana" });

            Assert.Contains("Indoors", done);
            Assert.Contains("Ana", done);
        }
    }
}
