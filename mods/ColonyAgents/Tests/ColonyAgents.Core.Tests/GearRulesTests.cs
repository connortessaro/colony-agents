using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class GearRulesTests
    {
        private static readonly GearFacts Revolver = new GearFacts(GearKind.Weapon, "revolver", 60, 95);
        private static readonly GearFacts Parka = new GearFacts(GearKind.Apparel, "parka", 61, 96);

        [Fact]
        public void AnItemWithNoProblemIsNotRefused()
        {
            Assert.Null(GearRules.Refusal(Revolver));
            Assert.Null(GearRules.Refusal(Parka));
        }

        [Fact]
        public void EachProblemRefusesTheItem()
        {
            Assert.NotNull(GearRules.Refusal(Revolver with { Reachable = false }));
            Assert.NotNull(GearRules.Refusal(Revolver with { Forbidden = true }));
            Assert.NotNull(GearRules.Refusal(Revolver with { ClaimedByOther = true }));
            Assert.NotNull(GearRules.Refusal(Revolver with { Burning = true }));
            Assert.NotNull(GearRules.Refusal(Revolver with { IncapableOfViolence = true }));
            Assert.NotNull(GearRules.Refusal(Revolver with { IncapableOfShooting = true }));
            Assert.NotNull(GearRules.Refusal(Revolver with { CannotManipulate = true }));
            Assert.NotNull(GearRules.Refusal(Parka with { MissingBodyParts = true }));
            Assert.NotNull(GearRules.Refusal(Parka with { WouldReplaceLockedApparel = true }));
        }

        [Fact]
        public void TheGameReasonIsPassedOn()
        {
            Assert.Contains("Biocoded for someone else", GearRules.Refusal(Revolver with { GameRefusal = "Biocoded for someone else" }));
        }

        [Fact]
        public void WhatThePawnCannotDoIsReportedBeforeWhereTheItemIs()
        {
            Assert.Equal(
                GearRules.Refusal(Revolver with { IncapableOfViolence = true }),
                GearRules.Refusal(Revolver with { IncapableOfViolence = true, Reachable = false, Forbidden = true }));
            Assert.Equal(
                GearRules.Refusal(Parka with { MissingBodyParts = true }),
                GearRules.Refusal(Parka with { MissingBodyParts = true, Reachable = false }));
        }

        [Fact]
        public void AnUnreachableItemIsReportedBeforeAForbiddenOne()
        {
            Assert.Equal(
                GearRules.Refusal(Revolver with { Reachable = false }),
                GearRules.Refusal(Revolver with { Reachable = false, Forbidden = true, ClaimedByOther = true }));
        }

        [Fact]
        public void WeaponAndApparelRefusalsDiffer()
        {
            Assert.NotEqual(GearRules.NoneFound(GearKind.Weapon, "rifle"), GearRules.NoneFound(GearKind.Apparel, "rifle"));
            Assert.NotEqual(GearRules.AlreadyHave(GearKind.Weapon, "rifle"), GearRules.AlreadyHave(GearKind.Apparel, "rifle"));
            Assert.Contains("rifle", GearRules.NoneFound(GearKind.Weapon, "rifle"));
            Assert.Contains("rifle", GearRules.AlreadyHave(GearKind.Apparel, "rifle"));
        }

        [Fact]
        public void TheStartedTextNamesTheItemAndItsCell()
        {
            string started = GearRules.Started(Revolver);

            Assert.Contains("revolver", started);
            Assert.Contains("(60,95)", started);
        }
    }
}
