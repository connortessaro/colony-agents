using System;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class CaptureToolTests
    {
        private static CaptureCandidate DownedRaider => new CaptureCandidate("Jake", "pirate gunner", "Rough Pirates", 50, 30) { Hostile = true, Downed = true };

        private static ColonistAction Called(string arguments)
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("capture", arguments), ToolSets.Overseer, out ColonistAction? action, out string error), error);
            return action;
        }

        private static ColonistAction Typed(string line)
        {
            Assert.True(ActionText.TryParse(line, out ColonistAction? action, out string error), error);
            return action;
        }

        [Fact]
        public void AToolCallNamesThePawnByLabelOrByCell()
        {
            Assert.Equal(new CapturePawn(new PawnNamed("Jake")), Called(@"{""label"":""Jake""}"));
            Assert.Equal(new CapturePawn(new PawnAtCell(50, 30)), Called(@"{""x"":50,""z"":30}"));
            Assert.Equal(new CapturePawn(new PawnNamed("Jake"), "Anna", "Outlander Union"), Called(@"{""label"":""Jake"",""colonist"":""Anna"",""anger_faction"":""Outlander Union""}"));
        }

        [Fact]
        public void AToolCallWithNoPawnIsRefused()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("capture", @"{""colonist"":""Anna""}"), ToolSets.Overseer, out _, out string error));
            Assert.Contains("label", error);
        }

        [Fact]
        public void TheHotkeyLineReadsTheSameOrderAndRoundTrips()
        {
            Assert.Equal(new CapturePawn(new PawnNamed("Jake")), Typed("capture Jake"));
            Assert.Equal(new CapturePawn(new PawnAtCell(50, 30), "Anna"), Typed("capture 50 30 by Anna"));
            Assert.Equal(new CapturePawn(new PawnNamed("pirate gunner"), "Anna", "Outlander Union"), Typed("capture pirate gunner by Anna angering Outlander Union"));
            foreach (string line in new[] { "capture Jake", "capture 50 30 by Anna", "capture pirate gunner by Anna angering Outlander Union" })
                Assert.Equal(Typed(line), Typed(Typed(line).Line));
        }

        [Fact]
        public void TheTargetIsFoundByNameKindOrCell()
        {
            var candidates = new[] { new CaptureCandidate("Ivy", "trader", "Outlander Union", 10, 10), DownedRaider };

            Assert.True(PrisonRules.TryPickTarget(new PawnNamed("jake"), candidates, out int byName, out _));
            Assert.Equal(1, byName);
            Assert.True(PrisonRules.TryPickTarget(new PawnNamed("Pirate gunner"), candidates, out int byKind, out _));
            Assert.Equal(1, byKind);
            Assert.True(PrisonRules.TryPickTarget(new PawnAtCell(10, 10), candidates, out int byCell, out _));
            Assert.Equal(0, byCell);
        }

        [Fact]
        public void AKindLabelPicksADownedPawnOverAStandingOneThatIsNearer()
        {
            var candidates = new[] { DownedRaider with { Name = "Rex", Downed = false }, DownedRaider };

            Assert.True(PrisonRules.TryPickTarget(new PawnNamed("pirate gunner"), candidates, out int index, out _));
            Assert.Equal(1, index);
        }

        [Fact]
        public void AnUnknownTargetIsRefusedListingTheDownedHostiles()
        {
            var candidates = new[] { DownedRaider };

            Assert.False(PrisonRules.TryPickTarget(new PawnNamed("Bob"), candidates, out _, out string byName));
            Assert.Contains("Bob", byName);
            Assert.Contains("Jake", byName);
            Assert.False(PrisonRules.TryPickTarget(new PawnAtCell(1, 2), candidates, out _, out string byCell));
            Assert.Contains("(1,2)", byCell);
            Assert.Contains("(50,30)", byCell);
        }

        [Fact]
        public void APawnThatIsNotDownedOrCannotBeCapturedOrIsAPrisonerIsRefused()
        {
            Assert.Null(PrisonRules.WhyNotCapture(DownedRaider, ""));
            Assert.Contains("downed", PrisonRules.WhyNotCapture(DownedRaider with { Downed = false }, ""));
            Assert.Contains("cannot be captured", PrisonRules.WhyNotCapture(DownedRaider with { CanBeCaptured = false }, ""));
            Assert.Contains("prisoner", PrisonRules.WhyNotCapture(DownedRaider with { IsPrisoner = true }, ""));
        }

        [Fact]
        public void CapturingAPawnOfAFactionThatIsNotHostileIsRefusedUntilThatFactionIsNamed()
        {
            CaptureCandidate trader = new CaptureCandidate("Ivy", "trader", "Outlander Union", 10, 10) { Downed = true, AngersFaction = true };

            string? refusal = PrisonRules.WhyNotCapture(trader, "");
            Assert.NotNull(refusal);
            Assert.Contains("Outlander Union", refusal);
            Assert.Contains("anger_faction", refusal);
            Assert.NotNull(PrisonRules.WhyNotCapture(trader, "Rough Pirates"));
            Assert.Null(PrisonRules.WhyNotCapture(trader, "outlander union"));
        }

        [Fact]
        public void TheNearestColonistWhoCanActAndReachCaptures()
        {
            var captors = new[]
            {
                new CaptorFacts("Anna", 5) { WhyNotAble = "is downed" },
                new CaptorFacts("Bob", 8) { CanReach = false },
                new CaptorFacts("Cara", 20) { CanReach = true },
                new CaptorFacts("Dan", 12) { CanReach = true },
            };

            Assert.True(PrisonRules.TryPickCaptor("", captors, "Jake", out int nearest, out _));
            Assert.Equal("Dan", captors[nearest].Name);
            Assert.True(PrisonRules.TryPickCaptor("cara", captors, "Jake", out int named, out _));
            Assert.Equal("Cara", captors[named].Name);
        }

        [Fact]
        public void ANamedColonistWhoCannotActOrReachIsRefusedWithTheCause()
        {
            var captors = new[] { new CaptorFacts("Anna", 5) { WhyNotAble = "is downed" }, new CaptorFacts("Bob", 8) { CanReach = false } };

            Assert.False(PrisonRules.TryPickCaptor("Anna", captors, "Jake", out _, out string downed));
            Assert.Contains("downed", downed);
            Assert.False(PrisonRules.TryPickCaptor("Bob", captors, "Jake", out _, out string unreachable));
            Assert.Contains("reach", unreachable);
            Assert.False(PrisonRules.TryPickCaptor("Zed", captors, "Jake", out _, out string unknown));
            Assert.Contains("Zed", unknown);
            Assert.False(PrisonRules.TryPickCaptor("", captors, "Jake", out _, out string nobody));
            Assert.Contains("reach", nobody);
        }

        [Fact]
        public void WithNoPrisonerBedTheRefusalSaysHowToMakeOne()
        {
            Assert.Contains("prison_bed", PrisonRules.NoPrisonerBed("Jake"));
        }

        [Fact]
        public void AStartedCaptureNamesTheCaptorThePawnAndTheBed()
        {
            Done done = PrisonRules.CaptureStarted("Dan", DownedRaider, 40, 22);

            Assert.Contains("Dan", done.Description);
            Assert.Contains("Jake", done.Description);
            Assert.Contains("(40,22)", done.Description);
        }
    }
}
