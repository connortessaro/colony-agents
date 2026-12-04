using System.Collections.Generic;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ArmRulesTests
    {
        private static readonly GearFacts Revolver = new GearFacts(GearKind.Weapon, "Ruger Redhawk", 60, 95);
        private static readonly AmmoToFetch Cartridges = new AmmoToFetch(".44 Magnum cartridge", 24, 63, 97);

        [Fact]
        public void AColonistWhoCanFightIsNotRefused()
        {
            Assert.Null(ArmRules.ColonistRefusal("Stanley", downed: false, inMentalBreak: false, incapableOfViolence: false));
        }

        [Fact]
        public void EachColonistProblemNamesTheColonistAndTheCause()
        {
            string? downed = ArmRules.ColonistRefusal("Stanley", downed: true, inMentalBreak: false, incapableOfViolence: false);
            string? broken = ArmRules.ColonistRefusal("Stanley", downed: false, inMentalBreak: true, incapableOfViolence: false);
            string? peaceful = ArmRules.ColonistRefusal("Anna", downed: false, inMentalBreak: false, incapableOfViolence: true);

            Assert.Contains("Stanley", downed);
            Assert.Contains("down", downed);
            Assert.Contains("Stanley", broken);
            Assert.Contains("mental break", broken);
            Assert.Contains("Anna", peaceful);
            Assert.Contains("violence", peaceful);
        }

        [Fact]
        public void AWeaponWithNoProblemIsNotRefused()
        {
            Assert.Null(ArmRules.WeaponRefusal("Stanley", Revolver));
        }

        [Fact]
        public void EachWeaponProblemRefusesIt()
        {
            Assert.NotNull(ArmRules.WeaponRefusal("Stanley", Revolver with { IncapableOfShooting = true }));
            Assert.NotNull(ArmRules.WeaponRefusal("Stanley", Revolver with { CannotManipulate = true }));
            Assert.NotNull(ArmRules.WeaponRefusal("Stanley", Revolver with { ClaimedByOther = true }));
            Assert.NotNull(ArmRules.WeaponRefusal("Stanley", Revolver with { Burning = true }));
        }

        [Fact]
        public void AnUnreachableWeaponNamesTheColonistTheWeaponAndItsCell()
        {
            string? refusal = ArmRules.WeaponRefusal("Stanley", Revolver with { Reachable = false });

            Assert.Contains("Stanley", refusal);
            Assert.Contains("reach", refusal);
            Assert.Contains("Ruger Redhawk", refusal);
            Assert.Contains("(60,95)", refusal);
        }

        [Fact]
        public void AColonistWhoCannotShootIsToldSoBeforeWhereTheGunIs()
        {
            string? refusal = ArmRules.WeaponRefusal("Shad", Revolver with { IncapableOfShooting = true, Reachable = false });

            Assert.Contains("shooting", refusal);
        }

        [Fact]
        public void TheGameReasonIsPassedOn()
        {
            Assert.Contains("Biocoded for someone else", ArmRules.WeaponRefusal("Stanley", Revolver with { GameRefusal = "Biocoded for someone else" }));
        }

        [Fact]
        public void AWeaponNotFoundIsNamed()
        {
            Assert.Contains("Ruger Redhawk", ArmRules.NoneFound("Ruger Redhawk"));
        }

        [Fact]
        public void ArmingWithAGunNamesTheGunAndTheAmmoItBrings()
        {
            string started = ArmRules.Started("Stanley", Revolver, Cartridges);

            Assert.Contains("Stanley", started);
            Assert.Contains("Ruger Redhawk", started);
            Assert.Contains("(60,95)", started);
            Assert.Contains("24", started);
            Assert.Contains(".44 Magnum cartridge", started);
            Assert.Contains("(63,97)", started);
        }

        [Fact]
        public void ArmingWithAGunAndNoAmmoInReachSaysItCannotShoot()
        {
            string started = ArmRules.Started("Stanley", Revolver, new NoAmmoToFetch());

            Assert.Contains("Ruger Redhawk", started);
            Assert.Contains("no ammo", started);
        }

        [Fact]
        public void EachAmmoPlanGivesADifferentStartedText()
        {
            var texts = new HashSet<string>
            {
                ArmRules.Started("Stanley", Revolver, new NoAmmoNeeded()),
                ArmRules.Started("Stanley", Revolver, new AmmoCarried()),
                ArmRules.Started("Stanley", Revolver, Cartridges),
                ArmRules.Started("Stanley", Revolver, new NoAmmoToFetch()),
            };

            Assert.Equal(4, texts.Count);
        }

        [Fact]
        public void HoldingTheWeaponAlreadyNamesItAndWhetherAmmoIsCarried()
        {
            string carried = ArmRules.AlreadyHolds("Stanley", "Ruger Redhawk", new AmmoCarried());
            string none = ArmRules.AlreadyHolds("Stanley", "Ruger Redhawk", new NoAmmoToFetch());

            Assert.Contains("Ruger Redhawk", carried);
            Assert.Contains("no ammo", none);
            Assert.NotEqual(carried, none);
        }

        [Fact]
        public void FetchingAmmoForAHeldGunNamesTheAmmoCountAndCell()
        {
            string fetching = ArmRules.FetchingAmmo("Stanley", "Ruger Redhawk", Cartridges);

            Assert.Contains("Ruger Redhawk", fetching);
            Assert.Contains("24", fetching);
            Assert.Contains(".44 Magnum cartridge", fetching);
            Assert.Contains("(63,97)", fetching);
        }

        [Theory]
        [InlineData(6, 100, 1000, 24)]
        [InlineData(6, 10, 1000, 10)]
        [InlineData(6, 100, 5, 5)]
        [InlineData(30, 500, 1000, 120)]
        [InlineData(0, 100, 1000, 20)]
        [InlineData(6, 100, 0, 0)]
        public void ACarryOfFourMagazinesIsTakenWithinTheStackAndWhatFits(int magazineSize, int roundsInStack, int roundsThatFit, int expected)
        {
            Assert.Equal(expected, ArmRules.RoundsToTake(magazineSize, roundsInStack, roundsThatFit));
        }
    }
}
