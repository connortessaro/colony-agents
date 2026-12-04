using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class HostileViewTests
    {
        private static readonly OverseenColonist Shad = new OverseenColonist("Shad", 30, "standing", 80, 60, 100);

        private static string Message(OverseenHostile[] hostiles, string[]? defenders = null)
        {
            var facts = new OverseerFacts(new[] { Shad }, new ColonyFacts(), 120, 110)
            {
                Hostiles = hostiles,
                Defenders = defenders ?? Array.Empty<string>(),
            };
            return OverseerText.UserMessage(facts, new OverseerMemory("", Array.Empty<DecisionNote>()));
        }

        private static string LineWith(string message, string part)
        {
            return message.Split('\n').Single(line => line.Contains(part));
        }

        [Fact]
        public void EachHostileShowsItsLabelWeaponCellAndDistanceFromTheColonyCenter()
        {
            string message = Message(new[]
            {
                new OverseenHostile("Tribal warrior", "club", 150, 150),
                new OverseenHostile("Tribal hunter", "knife", 126, 118),
            });

            string warrior = LineWith(message, "(150,150)");
            Assert.Contains("Tribal warrior", warrior);
            Assert.Contains("club", warrior);
            Assert.Contains("50", warrior);
            string hunter = LineWith(message, "(126,118)");
            Assert.Contains("Tribal hunter", hunter);
            Assert.Contains("knife", hunter);
            Assert.Contains("10", hunter);
        }

        [Fact]
        public void TheHostileListGivesTheCountAndPutsTheNearestFirst()
        {
            string message = Message(new[]
            {
                new OverseenHostile("Tribal warrior", "club", 150, 150),
                new OverseenHostile("Tribal hunter", "knife", 126, 118),
            });

            Assert.Contains("2", LineWith(message, "Hostiles"));
            Assert.True(message.IndexOf("(126,118)", StringComparison.Ordinal) < message.IndexOf("(150,150)", StringComparison.Ordinal));
        }

        [Fact]
        public void WithNoHostilesTheMessageSaysSo()
        {
            Assert.Contains("none", LineWith(Message(Array.Empty<OverseenHostile>()), "Hostiles"));
        }

        [Fact]
        public void TheMessageNamesTheColonistsDraftedToDefend()
        {
            string message = Message(new[] { new OverseenHostile("Tribal warrior", "club", 150, 150) }, new[] { "Shad", "Stanley" });

            string defending = LineWith(message, "Stanley");
            Assert.Contains("Shad", defending);
        }
    }
}
