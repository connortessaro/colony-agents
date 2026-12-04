using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class MarkRulesTests
    {
        private static MarkTarget Grown(string label, bool isTree) => new MarkTarget(label, 3, 4, isTree, ReadyNow: true, AlreadyMarked: false);

        [Fact]
        public void HuntPicksTheAnimalItWasAskedForEvenWhenAnotherIsNearer()
        {
            var nearestFirst = new[] { new NearbyAnimal("warg", 6, 5), new NearbyAnimal("tortoise", 9, 5) };

            Assert.Equal(new NearbyAnimal("tortoise", 9, 5), MarkRules.PickAnimal("Tortoise", nearestFirst));
        }

        [Fact]
        public void HuntWithNoSuchAnimalNearbyMarksNothingAndNamesTheAnimalsThere()
        {
            var nearestFirst = new[] { new NearbyAnimal("warg", 6, 5) };

            Assert.Null(MarkRules.PickAnimal("tortoise", nearestFirst));
            string refusal = MarkRules.NoSuchAnimalNear("tortoise", 5, 5, nearestFirst);
            Assert.Contains("there is no tortoise within 10 cells of (5,5)", refusal);
            Assert.Contains("warg at (6,5)", refusal);
        }

        [Fact]
        public void AnEmptyCellIsRefusedWithWhatWasMissing()
        {
            Assert.Equal("there is no tree at (3,4)", MarkRules.NothingThere(WorkToMark.Chop, 3, 4));
            Assert.Equal("there is no plant at (3,4)", MarkRules.NothingThere(WorkToMark.Harvest, 3, 4));
            Assert.Equal("there is no wild animal within 10 cells of (3,4). Animals move. Take a cell from Nearest wild animals and try again",
                MarkRules.NothingThere(WorkToMark.Hunt, 3, 4));
            Assert.Equal("there is no rock to mine at (3,4)", MarkRules.NothingThere(WorkToMark.Mine, 3, 4));
        }

        [Fact]
        public void AHuntRefusalSaysHowFarAroundTheCellTheAnimalMayHaveMoved()
        {
            Assert.Equal(10, MarkRules.HuntSearchCells);
            Assert.Equal("there is no wild animal within 10 cells of (-7,15). Animals move. Take a cell from Nearest wild animals and try again",
                MarkRules.NothingThere(WorkToMark.Hunt, -7, 15));
        }

        [Fact]
        public void ChopNeedsAGrownTree()
        {
            Assert.Equal("the grass at (3,4) is not a tree", MarkRules.Refusal(WorkToMark.Chop, Grown("grass", isTree: false)));
            Assert.Equal("the oak tree at (3,4) is too young to give wood",
                MarkRules.Refusal(WorkToMark.Chop, Grown("oak tree", isTree: true) with { ReadyNow = false }));
            Assert.Null(MarkRules.Refusal(WorkToMark.Chop, Grown("oak tree", isTree: true)));
        }

        [Fact]
        public void HarvestSendsTreesToChopAndNeedsARipePlant()
        {
            Assert.Equal("the oak tree at (3,4) is a tree: use chop", MarkRules.Refusal(WorkToMark.Harvest, Grown("oak tree", isTree: true)));
            Assert.Equal("the berry bush at (3,4) has nothing to harvest now",
                MarkRules.Refusal(WorkToMark.Harvest, Grown("berry bush", isTree: false) with { ReadyNow = false }));
            Assert.Null(MarkRules.Refusal(WorkToMark.Harvest, Grown("berry bush", isTree: false)));
        }

        [Fact]
        public void HuntAndMineTakeWhatIsFound()
        {
            Assert.Null(MarkRules.Refusal(WorkToMark.Hunt, Grown("hare", isTree: false)));
            Assert.Null(MarkRules.Refusal(WorkToMark.Mine, Grown("granite", isTree: false)));
        }

        [Fact]
        public void SomethingAlreadyMarkedIsRefused()
        {
            MarkTarget marked = Grown("oak tree", isTree: true) with { AlreadyMarked = true };
            Assert.Equal("the oak tree at (3,4) is already marked to chop", MarkRules.Refusal(WorkToMark.Chop, marked));
        }

        [Fact]
        public void AnAnimalAlreadyMarkedToHuntIsRefusedAtItsOwnCell()
        {
            MarkTarget hareNextToTheCell = new MarkTarget("hare", 5, 4, IsTree: false, ReadyNow: true, AlreadyMarked: true);
            Assert.Equal("the hare at (5,4) is already marked to hunt", MarkRules.Refusal(WorkToMark.Hunt, hareNextToTheCell));
        }

        [Fact]
        public void MarkedSaysWhatWasMarkedWhereAndWhichWorkDoesIt()
        {
            Assert.Equal("marked the hare at (5,4) to hunt as Hunting work",
                MarkRules.Marked(WorkToMark.Hunt, new MarkTarget("hare", 5, 4, IsTree: false, ReadyNow: true, AlreadyMarked: false)));
            Assert.Equal("marked the oak tree at (3,4) to chop as Plant cutting work",
                MarkRules.Marked(WorkToMark.Chop, Grown("oak tree", isTree: true)));
            Assert.Equal("marked the berry bush at (3,4) to harvest as Plant cutting work",
                MarkRules.Marked(WorkToMark.Harvest, Grown("berry bush", isTree: false)));
            Assert.Equal("marked the granite at (3,4) to mine as Mining work",
                MarkRules.Marked(WorkToMark.Mine, Grown("granite", isTree: false)));
        }

        [Fact]
        public void WorkWordsAreReadInAnyCaseAndWrittenBackLowercase()
        {
            Assert.True(MarkRules.TryReadWork("Chop", out WorkToMark chop));
            Assert.Equal(WorkToMark.Chop, chop);
            Assert.True(MarkRules.TryReadWork("MINE", out WorkToMark mine));
            Assert.Equal(WorkToMark.Mine, mine);
            Assert.False(MarkRules.TryReadWork("2", out _));
            Assert.False(MarkRules.TryReadWork("build", out _));
            Assert.Equal("harvest", MarkRules.Word(WorkToMark.Harvest));
            Assert.Equal("hunt", MarkRules.Word(WorkToMark.Hunt));
        }
    }
}
