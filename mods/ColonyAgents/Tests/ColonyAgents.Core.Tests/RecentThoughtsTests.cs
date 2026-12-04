using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class RecentThoughtsTests
    {
        [Fact]
        public void OnlyTheLastFiveThoughtsAreKeptOldestFirst()
        {
            var thoughts = new RecentThoughts();

            for (int number = 1; number <= 7; number++)
                thoughts.Add("thought " + number);

            Assert.Equal(new[] { "thought 3", "thought 4", "thought 5", "thought 6", "thought 7" }, thoughts.All);
        }

        [Fact]
        public void AnEmptyThoughtIsNotKept()
        {
            var thoughts = new RecentThoughts();

            thoughts.Add("");
            thoughts.Add("   ");

            Assert.Empty(thoughts.All);
        }

        [Fact]
        public void ThoughtsFromASaveComeBackInOrderAndOnlyTheLastFive()
        {
            var before = new RecentThoughts();
            for (int number = 1; number <= 5; number++)
                before.Add("thought " + number);
            var after = new RecentThoughts();

            after.AddSaved(new[] { "older" }.Concat(before.All).ToList());

            Assert.Equal(before.All, after.All);
        }

        [Fact]
        public void AnOverlongSavedThoughtIsCut()
        {
            var thoughts = new RecentThoughts();

            thoughts.AddSaved(new[] { new string('a', 1000) });

            Assert.Equal(RecentThoughts.MostCharacters, thoughts.All[0].Length);
        }
    }
}
