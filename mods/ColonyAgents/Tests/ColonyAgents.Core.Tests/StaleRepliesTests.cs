using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class StaleRepliesTests
    {
        private static readonly ColonistNow Working = new ColonistNow(Dead: false, InColony: true, Downed: false, InMentalBreak: false, Drafted: false, PlayerOrderedJobId: null);

        [Fact]
        public void AReplyForAColonistWhoseStateDidNotChangeIsKept()
        {
            Assert.Null(StaleReplies.WhyDropped(Working, Working));
        }

        [Theory]
        [InlineData("died")]
        [InlineData("left the colony")]
        [InlineData("went down")]
        [InlineData("mental break")]
        public void AReplyIsDroppedWhenTheColonistCanNoLongerActOnIt(string cause)
        {
            ColonistNow atReply = cause switch
            {
                "died" => Working with { Dead = true },
                "left the colony" => Working with { InColony = false },
                "went down" => Working with { Downed = true },
                _ => Working with { InMentalBreak = true },
            };

            Assert.Contains(cause, StaleReplies.WhyDropped(Working, atReply));
        }

        [Fact]
        public void AReplyIsDroppedWhenThePlayerChangedTheDraft()
        {
            Assert.Contains("player drafted", StaleReplies.WhyDropped(Working, Working with { Drafted = true }));
            Assert.Contains("player undrafted", StaleReplies.WhyDropped(Working with { Drafted = true }, Working));
        }

        [Fact]
        public void AReplyIsDroppedWhenThePlayerGaveANewOrder()
        {
            Assert.Contains("player gave", StaleReplies.WhyDropped(Working, Working with { PlayerOrderedJobId = 7 }));
            Assert.Contains("player gave", StaleReplies.WhyDropped(Working with { PlayerOrderedJobId = 7 }, Working with { PlayerOrderedJobId = 8 }));
        }

        [Fact]
        public void APlayerOrderGivenBeforeTheCallDoesNotDropTheReply()
        {
            ColonistNow ordered = Working with { PlayerOrderedJobId = 7 };

            Assert.Null(StaleReplies.WhyDropped(ordered, ordered));
        }
    }
}
