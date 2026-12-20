using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PlayerOrdersTests
    {
        [Fact]
        public void ANewOrderIsStillRunningUntilItsJobEnds()
        {
            var orders = new PlayerOrders();

            orders.Add(7, "equipping knife at (52,60)");
            Assert.Equal(JobEnding.StillRunning, Assert.Single(orders.Notes).Ending);

            orders.End(7, JobEnding.Describe("Succeeded"));
            Assert.Equal("finished", Assert.Single(orders.Notes).Ending);
        }

        [Fact]
        public void EndingOneOrderLeavesTheOthersAlone()
        {
            var orders = new PlayerOrders();
            orders.Add(1, "hauling steel at (3,4)");
            orders.Add(2, "equipping knife at (52,60)");

            orders.End(1, "interrupted by something else");

            Assert.Equal(new[] { "interrupted by something else", JobEnding.StillRunning }, orders.Notes.Select(note => note.Ending));
        }

        [Fact]
        public void TheSameJobIsNotedOnceHoweverOftenItIsSeen()
        {
            var orders = new PlayerOrders();

            orders.Add(7, "equipping knife at (52,60)");
            orders.End(7, "finished");
            orders.Add(7, "equipping knife at (52,60)");

            Assert.Equal("finished", Assert.Single(orders.Notes).Ending);
        }

        [Fact]
        public void OnlyTheLatestOrdersAreKept()
        {
            var orders = new PlayerOrders();

            for (int jobId = 1; jobId <= PlayerOrders.MostRemembered + 2; jobId++)
                orders.Add(jobId, "order " + jobId);

            Assert.Equal(PlayerOrders.MostRemembered, orders.Notes.Count);
            Assert.Equal("order 3", orders.Notes[0].Description);
            Assert.False(orders.Knows(1));
        }

        [Fact]
        public void AnOrderStillRunningAtSaveTimeHasAnUnknownEndingAfterTheLoad()
        {
            var orders = new PlayerOrders();

            orders.AddSaved(new[] { new PlayerOrderNote(4, "equipping knife at (52,60)", JobEnding.StillRunning), new PlayerOrderNote(5, "hauling steel at (3,4)", "finished") });

            Assert.Equal(new[] { JobEnding.NotKnownAfterLoad, "finished" }, orders.Notes.Select(note => note.Ending));
        }

        [Fact]
        public void TheRefusalNamesTheOrder()
        {
            Assert.Contains("equipping knife at (52,60)", PlayerOrders.Refusal("equipping knife at (52,60)"));
        }
    }
}
