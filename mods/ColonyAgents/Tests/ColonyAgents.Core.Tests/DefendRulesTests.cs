using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class DefendRulesTests
    {
        private static readonly DefenderFacts Shad = new DefenderFacts("Shad", CanDoViolence: true, Downed: false, InMentalState: false, CanBeDrafted: true);
        private static readonly DefenderFacts Stanley = Shad with { Name = "Stanley" };
        private static readonly DefenderFacts Anna = Shad with { Name = "Anna", CanDoViolence = false };

        [Fact]
        public void AColonistWhoCanFightAndIsUpGoesToFight()
        {
            Assert.Null(DefendRules.WhyNotFighting(Shad));
        }

        [Fact]
        public void ColonistsWhoCannotFightStayOutWithTheirCause()
        {
            Assert.Contains("violence", DefendRules.WhyNotFighting(Anna));
            Assert.Contains("down", DefendRules.WhyNotFighting(Shad with { Downed = true }));
            Assert.Contains("mental break", DefendRules.WhyNotFighting(Shad with { InMentalState = true }));
            Assert.Contains("drafted", DefendRules.WhyNotFighting(Shad with { CanBeDrafted = false }));
        }

        [Fact]
        public void DefendingNamesTheFightersTheCellAndWhoStaysOut()
        {
            Done done = Assert.IsType<Done>(DefendRules.Defended(130, 95, new[] { Shad, Stanley, Anna }, Array.Empty<Placement>(), Array.Empty<string>()));

            Assert.Contains("Shad", done.Description);
            Assert.Contains("Stanley", done.Description);
            Assert.Contains("(130,95)", done.Description);
            Assert.Contains("Anna", done.Description);
            Assert.Contains("violence", done.Description);
        }

        [Fact]
        public void DefendingSaysWhoCannotReachTheCell()
        {
            Done done = Assert.IsType<Done>(DefendRules.Defended(130, 95, new[] { Shad, Stanley }, Array.Empty<Placement>(), new[] { "Stanley" }));

            string stanleyPart = done.Description.Substring(done.Description.LastIndexOf("Stanley", StringComparison.Ordinal));
            Assert.Contains("reach", stanleyPart);
        }

        [Fact]
        public void DefendingWithNobodyAbleToFightIsRefusedWithEachCause()
        {
            Refused refused = Assert.IsType<Refused>(DefendRules.Defended(130, 95, new[] { Anna, Shad with { Downed = true } }, Array.Empty<Placement>(), Array.Empty<string>()));

            Assert.Contains("Anna", refused.Reason);
            Assert.Contains("violence", refused.Reason);
            Assert.Contains("Shad", refused.Reason);
            Assert.Contains("down", refused.Reason);
        }

        [Fact]
        public void DefendingSaysWhichCoverEachFighterGotOrThatNoneWasNear()
        {
            var placements = new[] { new Placement("Shad", 131, 96, "sandbags", 55), new Placement("Stanley", 129, 95, "", 0) };

            Done done = Assert.IsType<Done>(DefendRules.Defended(130, 95, new[] { Shad, Stanley }, placements, Array.Empty<string>()));

            string[] parts = done.Description.Split(';', '.');
            string shadPart = parts.Single(part => part.Contains("(131,96)"));
            Assert.Contains("Shad", shadPart);
            Assert.Contains("sandbags", shadPart);
            string stanleyPart = parts.Single(part => part.Contains("(129,95)"));
            Assert.Contains("Stanley", stanleyPart);
            Assert.Contains("no cover", stanleyPart);
        }

        [Fact]
        public void StandingDownNamesWhoWasUndrafted()
        {
            Done done = Assert.IsType<Done>(DefendRules.StoodDown(new[] { "Shad", "Stanley" }));

            Assert.Contains("Shad", done.Description);
            Assert.Contains("Stanley", done.Description);
            Assert.IsType<Refused>(DefendRules.StoodDown(Array.Empty<string>()));
        }

        [Theory]
        [InlineData(0, 2, true, true)]
        [InlineData(1, 2, true, false)]
        [InlineData(0, 0, true, false)]
        [InlineData(0, 2, false, false)]
        public void DefendersStandDownOnlyWhenNoHostileIsLeftAndTheOverseerPlays(int activeHostiles, int defendersDrafted, bool overseerPlays, bool standDown)
        {
            Assert.Equal(standDown, DefendRules.ShouldStandDown(activeHostiles, defendersDrafted, overseerPlays));
        }

        [Fact]
        public void TheOverseerCanDefendAndStandDown()
        {
            ToolSet overseer = ToolSets.Overseer;

            Assert.True(ToolCallAction.TryMake(new ToolCall("defend", @"{""thought"":""raid"",""x"":130,""z"":95}"), overseer, out ColonistAction? defend, out _));
            Assert.Equal(new DefendCell(130, 95), defend);
            Assert.True(ToolCallAction.TryMake(new ToolCall("stand_down", @"{""thought"":""gone""}"), overseer, out ColonistAction? standDown, out _));
            Assert.Equal(new StandDown(), standDown);
            Assert.False(ToolCallAction.TryMake(new ToolCall("defend", @"{""x"":130}"), overseer, out _, out string error));
            Assert.Contains("z", error);
        }

        [Fact]
        public void TheDefendToolAsksForACell()
        {
            using JsonDocument tools = JsonDocument.Parse(ToolSets.Overseer.Schema().ToJsonString());
            JsonElement defend = tools.RootElement.EnumerateArray().Single(tool => tool.GetProperty("function").GetProperty("name").GetString() == "defend");
            List<string?> required = defend.GetProperty("function").GetProperty("parameters").GetProperty("required").EnumerateArray().Select(name => name.GetString()).ToList();

            Assert.Contains("x", required);
            Assert.Contains("z", required);
        }

        [Fact]
        public void TheHotkeyLineReadsDefendAndStandDown()
        {
            Assert.True(ActionText.TryParse("defend 130 95", out ColonistAction? defend, out _));
            Assert.Equal(new DefendCell(130, 95), defend);
            Assert.Equal("defend 130 95", defend!.Line);
            Assert.True(ActionText.TryParse("stand_down", out ColonistAction? standDown, out _));
            Assert.Equal(new StandDown(), standDown);
            Assert.False(ActionText.TryParse("defend 130", out _, out _));
        }
    }
}
