using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class RidersTests
    {
        private static Riders Read(string arguments)
        {
            return ToolCallAction.ReadRiders(new ToolCall("eat", arguments));
        }

        [Fact]
        public void ThoughtPlanAndAboutMeAreReadFromAnyToolCall()
        {
            Riders riders = ToolCallAction.ReadRiders(new ToolCall("goto", @"{""thought"":"" I am cold. "",""x"":1,""z"":2,""plan"":""find a coat"",""about_me"":""I hate the cold.""}"));

            Assert.Equal(new Riders("I am cold.", "find a coat", "I hate the cold."), riders);
        }

        [Fact]
        public void MissingRidersAreEmpty()
        {
            Assert.Equal(new Riders("", "", ""), Read("{}"));
            Assert.Equal(new Riders("", "", ""), Read(""));
        }

        [Fact]
        public void RidersThatAreNotTextAreEmpty()
        {
            Assert.Equal(new Riders("", "", ""), Read(@"{""thought"":3,""plan"":null,""about_me"":[""x""]}"));
        }

        [Fact]
        public void ArgumentsThatAreNotJsonGiveNoRiders()
        {
            Assert.Equal(new Riders("", "", ""), Read("thought=hi"));
        }

        [Fact]
        public void TextThatIsNotValidUnicodeLeavesOnlyThatRiderEmpty()
        {
            Assert.Equal(new Riders("I am fine.", "", ""), Read(@"{""thought"":""I am fine."",""plan"":""go \ud800""}"));
        }

        [Fact]
        public void RidersDropCharactersTheSaveFileCannotHold()
        {
            Assert.Equal(new Riders("I am hungry.", "eat first", "I cook."), Read(@"{""thought"":""I am\u0001 hungry."",""plan"":""eat\u0002 first"",""about_me"":""I\u0003 cook.""}"));
        }

        [Fact]
        public void ThePlanIsCutTo600CharactersAndAboutMeTo400()
        {
            string long1000 = new string('a', 1000);

            Riders riders = Read(@"{""thought"":""" + long1000 + @""",""plan"":""" + long1000 + @""",""about_me"":""" + long1000 + @"""}");

            Assert.Equal(PlanNote.MostCharacters, riders.Plan.Length);
            Assert.Equal(IdentityText.MostCharacters, riders.AboutMe.Length);
            Assert.Equal(RecentThoughts.MostCharacters, riders.Thought.Length);
            Assert.Equal(600, PlanNote.MostCharacters);
            Assert.Equal(400, IdentityText.MostCharacters);
        }
    }
}
