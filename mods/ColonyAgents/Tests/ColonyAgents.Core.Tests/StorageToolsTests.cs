using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class StorageToolsTests
    {
        private static ColonistAction FromCall(string tool, string json)
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall(tool, json), ToolSets.Overseer, out ColonistAction? action, out string error), error);
            return action!;
        }

        private static ColonistAction FromLine(string line)
        {
            Assert.True(ActionText.TryParse(line, out ColonistAction? action, out string error), error);
            return action!;
        }

        [Fact]
        public void AcceptNamesAStockpileARuleAndWhat()
        {
            Assert.Equal(new SetAccepts("Stockpile zone 1", StorageRule.Only, "meals"),
                FromCall("accept", @"{""stockpile"":""Stockpile zone 1"",""rule"":""only"",""what"":""meals"",""thought"":""t""}"));
            Assert.Equal(new SetAccepts("Stockpile zone 1", StorageRule.Disallow, "raw food"),
                FromLine("accept disallow raw food in Stockpile zone 1"));
        }

        [Fact]
        public void AcceptRefusesAnUnknownRule()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("accept", @"{""stockpile"":""Stockpile zone 1"",""rule"":""prefer"",""what"":""meals""}"), ToolSets.Overseer, out _, out string error));
            Assert.Contains("only", error);
            Assert.False(ActionText.TryParse("accept only meals", out _, out _));
        }

        [Fact]
        public void StockpilePriorityTakesOneOfTheGamesLevels()
        {
            Assert.Equal(new SetStockpilePriority("Stockpile zone 1", StockpilePriority.Important),
                FromCall("stockpile_priority", @"{""stockpile"":""Stockpile zone 1"",""priority"":""Important""}"));
            Assert.Equal(new SetStockpilePriority("Stockpile zone 2", StockpilePriority.Critical),
                FromLine("stockpile_priority critical Stockpile zone 2"));
            Assert.False(ToolCallAction.TryMake(new ToolCall("stockpile_priority", @"{""stockpile"":""Stockpile zone 1"",""priority"":""high""}"), ToolSets.Overseer, out _, out string error));
            Assert.Contains("preferred", error);
        }

        [Fact]
        public void DeleteZoneNamesTheZone()
        {
            Assert.Equal(new DeleteZone("Growing zone 1"), FromCall("delete_zone", @"{""zone"":""Growing zone 1""}"));
            Assert.Equal(new DeleteZone("Stockpile zone 1"), FromLine("delete_zone Stockpile zone 1"));
        }

        [Fact]
        public void ShrinkZoneNamesTheZoneAndARectangle()
        {
            Assert.Equal(new ShrinkZone("Stockpile zone 1", 10, 12, 14, 11),
                FromCall("shrink_zone", @"{""zone"":""Stockpile zone 1"",""x"":10,""z"":12,""x2"":14,""z2"":11}"));
            Assert.Equal(new ShrinkZone("Stockpile zone 1", 10, 12, 14, 11), FromLine("shrink_zone 10 12 14 11 Stockpile zone 1"));
            Assert.False(ActionText.TryParse("shrink_zone 10 12 Stockpile zone 1", out _, out _));
        }

        [Fact]
        public void UnforbidTakesEverythingOrALabel()
        {
            Assert.Equal(new Unforbid("everything"), FromCall("unforbid", @"{""what"":""everything""}"));
            Assert.Equal(new Unforbid("Simple meal"), FromLine("unforbid Simple meal"));
        }

        [Fact]
        public void TheSystemPromptNamesTheToolsThatKeepMealsUsable()
        {
            Assert.Contains("accept", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("unforbid", OverseerText.SystemFor(ToolSets.Overseer));
            Assert.Contains("meals", OverseerText.SystemFor(ToolSets.Overseer));
        }

        [Fact]
        public void EachOrderLineReadsBackAsTheSameOrder()
        {
            ColonistAction[] orders =
            {
                new SetAccepts("Stockpile zone 1", StorageRule.Allow, "simple meal"),
                new SetStockpilePriority("Stockpile zone 1", StockpilePriority.Low),
                new DeleteZone("Growing zone 2"),
                new ShrinkZone("Stockpile zone 1", 1, 2, 3, 4),
                new Unforbid("meals"),
            };
            foreach (ColonistAction order in orders)
                Assert.Equal(order, FromLine(order.Line));
        }
    }
}
