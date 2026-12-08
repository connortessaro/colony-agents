using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class OrderOutcomesTests
    {
        private const int Hour = GameTime.TicksPerHour;
        private const int Day = GameTime.TicksPerDay;

        private static readonly BlueprintsTarget Walls = new BlueprintsTarget(new[] { new PlacedBlueprint("Wall", false, 1, 1), new PlacedBlueprint("Wall", false, 1, 2) });
        private static readonly BillTarget Meals = new BillTarget("Bill_7");

        private static OrderReading Reading(OrderProgress progress, params StallCause[] causes) => new OrderReading(progress, causes);

        private static IReadOnlyList<string> Update(OrderOutcomes outcomes, int tick, OrderReading reading) => outcomes.Update(order => reading, tick).Lines;

        [Fact]
        public void AnOpenOrderShowsItsProgressReadFromTheGame()
        {
            var outcomes = new OrderOutcomes();
            outcomes.Track("build_room 1 1 5 5", Walls, 0, new BlueprintProgress(Built: 0, Frames: 0, Waiting: 20, Removed: 0));

            string line = Update(outcomes, 3 * Hour, Reading(new BlueprintProgress(Built: 12, Frames: 2, Waiting: 6, Removed: 0))).Single();

            Assert.Contains("build_room 1 1 5 5", line);
            Assert.Contains("12 of 20 built", line);
            Assert.Contains("2 ", line);
            Assert.Contains("6 ", line);
            Assert.Single(outcomes.Tracked);
        }

        [Fact]
        public void AFinishedOrderIsReportedUntilTheModelHasReadIt()
        {
            var outcomes = new OrderOutcomes();
            outcomes.Track("build bed 4 4", Walls, 0, new BlueprintProgress(0, 0, 1, 0));
            OrderReading built = Reading(new BlueprintProgress(Built: 1, Frames: 0, Waiting: 0, Removed: 0));

            OrderProgressReport unanswered = outcomes.Update(order => built, Hour);
            OrderProgressReport retried = outcomes.Update(order => built, 2 * Hour);
            outcomes.Forget(retried.Ended);

            Assert.Contains("finished", unanswered.Lines.Single());
            Assert.Contains("finished", retried.Lines.Single());
            Assert.Equal(new OrderTarget[] { Walls }, retried.Ended);
            Assert.Empty(outcomes.Tracked);
            Assert.Empty(Update(outcomes, 3 * Hour, built));
        }

        [Fact]
        public void ForgettingEndedOrdersKeepsTheOpenOnes()
        {
            var outcomes = new OrderOutcomes();
            outcomes.Track("build bed 4 4", Walls, 0, new BlueprintProgress(0, 0, 1, 0));
            outcomes.Track("bill simple meal at fueled stove keep 10", Meals, 0, new BillProgress(true, "simple meal", 0, 10));

            OrderProgressReport report = outcomes.Update(order => order.Target == Walls ? Reading(new BlueprintProgress(1, 0, 0, 0)) : Reading(new BillProgress(true, "simple meal", 2, 10)), Hour);
            outcomes.Forget(report.Ended);

            Assert.Equal(Meals, outcomes.Tracked.Single().Target);
        }

        [Fact]
        public void EachKindOfOrderIsFinishedByWhatTheGameShows()
        {
            Assert.Equal(OrderState.Finished, OutcomeRules.State(new BillProgress(true, "simple meal", InStock: 10, Keep: 10)));
            Assert.Equal(OrderState.Open, OutcomeRules.State(new BillProgress(true, "simple meal", InStock: 9, Keep: 10)));
            Assert.Equal(OrderState.Finished, OutcomeRules.State(new StockpileProgress(true, Cells: 20, CellsHolding: 1, StacksAccepted: 1)));
            Assert.Equal(OrderState.Open, OutcomeRules.State(new StockpileProgress(true, Cells: 20, CellsHolding: 0, StacksAccepted: 0)));
            Assert.Equal(OrderState.Finished, OutcomeRules.State(new ResearchProgress(Finished: true, IsCurrent: false, Percent: 100)));
            Assert.Equal(OrderState.Open, OutcomeRules.State(new ResearchProgress(Finished: false, IsCurrent: true, Percent: 40)));
            Assert.Equal(OrderState.Open, OutcomeRules.State(new BlueprintProgress(Built: 3, Frames: 1, Waiting: 0, Removed: 0)));
        }

        [Fact]
        public void AnOrderWhoseTargetIsGoneIsReportedThenForgotten()
        {
            Assert.Equal(OrderState.Gone, OutcomeRules.State(new BillProgress(false, "", 0, 0)));
            Assert.Equal(OrderState.Gone, OutcomeRules.State(new StockpileProgress(false, 0, 0, 0)));
            Assert.Equal(OrderState.Gone, OutcomeRules.State(new ResearchProgress(Finished: false, IsCurrent: false, Percent: 30)));
            Assert.Equal(OrderState.Gone, OutcomeRules.State(new BlueprintProgress(Built: 0, Frames: 0, Waiting: 0, Removed: 4)));

            var outcomes = new OrderOutcomes();
            outcomes.Track("bill simple meal at fueled stove keep 10", Meals, 0, new BillProgress(true, "simple meal", 0, 10));
            OrderProgressReport report = outcomes.Update(order => Reading(new BillProgress(false, "", 0, 0)), Hour);
            outcomes.Forget(report.Ended);

            Assert.Contains("removed", report.Lines.Single());
            Assert.Empty(outcomes.Tracked);
        }

        [Fact]
        public void AnOrderWithoutProgressForHoursIsStalledAndNamesTheLikelyCause()
        {
            var outcomes = new OrderOutcomes();
            outcomes.Track("bill simple meal at fueled stove keep 10", Meals, 0, new BillProgress(true, "simple meal", 4, 10));
            OrderReading stuck = Reading(new BillProgress(true, "simple meal", 4, 10), new NobodyDoesWork("Cooking", NobodyCan: false));

            string early = Update(outcomes, OrderOutcomes.StallTicks - Hour, stuck).Single();
            string stalled = Update(outcomes, OrderOutcomes.StallTicks, stuck).Single();

            Assert.DoesNotContain("Cooking", early);
            Assert.Contains("4 of 10", stalled);
            Assert.Contains("Cooking", stalled);
            Assert.Contains((OrderOutcomes.StallTicks / Hour).ToString(), stalled);
        }

        [Fact]
        public void ProgressRestartsTheStallClock()
        {
            var outcomes = new OrderOutcomes();
            outcomes.Track("bill simple meal at fueled stove keep 10", Meals, 0, new BillProgress(true, "simple meal", 4, 10));
            Update(outcomes, OrderOutcomes.StallTicks - Hour, Reading(new BillProgress(true, "simple meal", 6, 10)));

            string line = Update(outcomes, OrderOutcomes.StallTicks + Hour, Reading(new BillProgress(true, "simple meal", 6, 10), new NobodyDoesWork("Cooking", false))).Single();

            Assert.DoesNotContain("Cooking", line);
        }

        [Fact]
        public void AStalledOrderIsGivenUpAfterDaysWithALastLine()
        {
            var outcomes = new OrderOutcomes();
            outcomes.Track("research electricity", new ResearchTarget("Electricity"), 0, new ResearchProgress(false, true, 10));
            OrderReading stuck = Reading(new ResearchProgress(false, true, 10), new NoResearchBench());

            OrderProgressReport report = outcomes.Update(order => stuck, OrderOutcomes.GiveUpTicks);
            outcomes.Forget(report.Ended);

            Assert.Contains("given up", report.Lines.Single());
            Assert.Contains("research bench", report.Lines.Single());
            Assert.Empty(outcomes.Tracked);
            Assert.Equal(3 * Day, OrderOutcomes.GiveUpTicks);
        }

        [Fact]
        public void CausesNameTheMaterialTheIngredientsTheCellAndThePowerlessBench()
        {
            Assert.Contains("120", OutcomeRules.CauseText(new StallCause[] { new MaterialShort("wood", Needed: 120, OnMap: 40) }));
            Assert.Contains("40", OutcomeRules.CauseText(new StallCause[] { new MaterialShort("wood", Needed: 120, OnMap: 40) }));
            Assert.Contains("wood", OutcomeRules.CauseText(new StallCause[] { new MaterialShort("wood", 120, 40) }));
            Assert.Contains("raw food", OutcomeRules.CauseText(new StallCause[] { new IngredientsMissing(new[] { "raw food" }) }));
            Assert.Contains("(7,9)", OutcomeRules.CauseText(new StallCause[] { new CannotReach("wall", 7, 9) }));
            Assert.Contains("electric stove", OutcomeRules.CauseText(new StallCause[] { new NoPower("electric stove") }));
            Assert.Contains("Hauling", OutcomeRules.CauseText(new StallCause[] { new NobodyDoesWork("Hauling", NobodyCan: true) }));
            Assert.Contains("3", OutcomeRules.CauseText(new StallCause[] { new NothingToStore(Forbidden: 3) }));
            Assert.NotEmpty(OutcomeRules.CauseText(Array.Empty<StallCause>()));
        }

        [Fact]
        public void NobodyWithTheWorkComesBeforeAShortMaterial()
        {
            string text = OutcomeRules.CauseText(new StallCause[] { new MaterialShort("steel", 50, 0), new NobodyDoesWork("Construction", false) });

            Assert.True(text.IndexOf("Construction", StringComparison.Ordinal) < text.IndexOf("steel", StringComparison.Ordinal));
        }

        [Fact]
        public void OnlyTheNewestOrdersAreTracked()
        {
            var outcomes = new OrderOutcomes();
            for (int index = 0; index < OrderOutcomes.MostTracked + 2; index++)
                outcomes.Track("build bed " + index, new BlueprintsTarget(new[] { new PlacedBlueprint("Bed", false, index, 0) }), index, new BlueprintProgress(0, 0, 1, 0));

            Assert.Equal(OrderOutcomes.MostTracked, outcomes.Tracked.Count);
            Assert.Equal("build bed 2", outcomes.Tracked[0].Order);
        }

        [Fact]
        public void ANewOrderForTheSameBillReplacesTheOldOne()
        {
            var outcomes = new OrderOutcomes();
            outcomes.Track("bill simple meal at fueled stove keep 10", Meals, 0, new BillProgress(true, "simple meal", 0, 10));
            outcomes.Track("bill simple meal at fueled stove keep 20", Meals, Hour, new BillProgress(true, "simple meal", 0, 20));

            Assert.Equal("bill simple meal at fueled stove keep 20", outcomes.Tracked.Single().Order);
        }

        [Fact]
        public void RestoredOrdersKeepTheirStallClock()
        {
            var outcomes = new OrderOutcomes();
            outcomes.Track("research electricity", new ResearchTarget("Electricity"), 0, new ResearchProgress(false, true, 10));
            var restored = new OrderOutcomes();
            restored.Restore(outcomes.Tracked);

            Assert.Contains("given up", Update(restored, OrderOutcomes.GiveUpTicks, Reading(new ResearchProgress(false, true, 10))).Single());
        }

        [Fact]
        public void TheMessageShowsTheProgressLinesNearMyLastOrders()
        {
            var memory = new OverseerMemory(new[] { new DecisionNote("wait", new Done("no new orders")) })
            {
                OrderProgress = new[] { "build bed 4 4 (day 2): 0 of 1 built" },
            };

            string message = OverseerText.UserMessage(new OverseerFacts(Array.Empty<OverseenColonist>(), new ColonyFacts(), 0, 0), memory);

            int progress = message.IndexOf("0 of 1 built", StringComparison.Ordinal);
            Assert.True(progress > message.IndexOf("Colonists:", StringComparison.Ordinal));
            Assert.True(progress < message.IndexOf("wait: Done", StringComparison.Ordinal));
        }

        [Fact]
        public void TheOverseerIsToldToReadTheProgressOfItsOrders()
        {
            Assert.Contains(OrderOutcomes.Header.TrimEnd(':'), OverseerText.SystemFor(ToolSets.Overseer));
        }
    }
}
