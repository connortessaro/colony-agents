using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class CareToolsTests
    {
        private static ColonistAction Made(string tool, string arguments)
        {
            bool ok = ToolCallAction.TryMake(new ToolCall(tool, arguments), ToolSets.Pawn, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return action!;
        }

        private static string MakeError(string tool, string arguments)
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall(tool, arguments), ToolSets.Pawn, out _, out string error));
            return error;
        }

        private static ColonistAction Parsed(string line)
        {
            bool ok = ActionText.TryParse(line, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return action!;
        }

        [Fact]
        public void RescueAndTendNameTheirPatientAndStartAJob()
        {
            ColonistAction rescue = Made("rescue", "{\"patient\":\"Bo\"}");
            ColonistAction tend = Made("tend", "{\"patient\":\"Bo\"}");

            Assert.Equal(new Rescue("Bo"), rescue);
            Assert.Equal(new Tend("Bo"), tend);
            Assert.True(rescue.StartsJob);
            Assert.True(tend.StartsJob);
        }

        [Fact]
        public void APatientIsRequired()
        {
            Assert.Contains("patient", MakeError("rescue", "{}"));
            Assert.Contains("patient", MakeError("tend", "{}"));
        }

        [Fact]
        public void TheLineOfEachParsesBackToTheSameActionEvenWithAWholeName()
        {
            foreach (ColonistAction action in new ColonistAction[] { new Rescue("Bo"), new Tend("Bo Smith"), new Rescue("Ann Lee") })
                Assert.Equal(action, Parsed(action.Line));
        }
    }
}
