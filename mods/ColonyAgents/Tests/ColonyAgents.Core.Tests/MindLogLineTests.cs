using System.Text.Json;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class MindLogLineTests
    {
        private static readonly string PlanText = "eat, then chop trees near the river " + new string('a', 560);

        private static MindDecision Decision()
        {
            return new MindDecision(355644, "Snorton", "You are Snorton.\nNeeds:\n  Food 35%", "glm-5.3-flash", "I am hungry.", "", "eat", "Done: eating simple meal", 1840, new TokenUsage(900, 40), "", new Riders("I need food now.", PlanText, "I am Snorton, a cook."));
        }

        [Fact]
        public void LineIsOneLineOfJsonWithEveryField()
        {
            string line = MindLogLine.Build(Decision());

            Assert.DoesNotContain("\n", line);
            JsonElement parsed = JsonDocument.Parse(line).RootElement;
            Assert.Equal(355644, parsed.GetProperty("tick").GetInt32());
            Assert.Equal("Snorton", parsed.GetProperty("colonist").GetString());
            Assert.Equal("You are Snorton.\nNeeds:\n  Food 35%", parsed.GetProperty("prompt").GetString());
            Assert.Equal("glm-5.3-flash", parsed.GetProperty("model").GetString());
            Assert.Equal("I am hungry.", parsed.GetProperty("thinking").GetString());
            Assert.Equal("eat", parsed.GetProperty("action").GetString());
            Assert.Equal("Done: eating simple meal", parsed.GetProperty("result").GetString());
            Assert.Equal(1840, parsed.GetProperty("latencyMs").GetInt32());
            Assert.Equal(900, parsed.GetProperty("promptTokens").GetInt32());
            Assert.Equal(40, parsed.GetProperty("completionTokens").GetInt32());
            Assert.Equal("", parsed.GetProperty("error").GetString());
            Assert.Equal("I need food now.", parsed.GetProperty("thought").GetString());
            Assert.Equal(PlanText, parsed.GetProperty("plan").GetString());
            Assert.Equal("I am Snorton, a cook.", parsed.GetProperty("aboutMe").GetString());
        }
    }
}
