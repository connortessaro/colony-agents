using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PlanNoteTests
    {
        [Fact]
        public void AShortNoteIsKeptWithoutTheSpacesAroundIt()
        {
            Assert.Equal("chop trees, then build a campfire", PlanNote.Cut("  chop trees, then build a campfire \n"));
        }

        [Fact]
        public void ANoteOverTheLimitKeepsOnlyItsFirst600Characters()
        {
            string written = new string('a', 600) + "bbb";

            string kept = PlanNote.Cut(written);

            Assert.Equal(600, kept.Length);
            Assert.Equal(new string('a', 600), kept);
        }

        [Fact]
        public void CuttingNeverSplitsATwoPartCharacter()
        {
            string written = new string('a', 599) + "\U0001F332" + "after";

            Assert.Equal(new string('a', 599), PlanNote.Cut(written));
        }

        [Fact]
        public void ANoteDropsCharactersTheSaveFileCannotHold()
        {
            Assert.Equal("plan go east", PlanNote.Cut("plan\u0001 go east"));
            Assert.Equal("saved your plan note", PlanNote.Saved("plan\u0001 go east"));
        }

        [Fact]
        public void SavingSaysWhenTheNoteWasCut()
        {
            Assert.Equal("saved your plan note", PlanNote.Saved("chop trees"));
            Assert.Equal("saved only the first 600 of 603 characters of your plan note", PlanNote.Saved(new string('a', 603)));
        }
    }
}
