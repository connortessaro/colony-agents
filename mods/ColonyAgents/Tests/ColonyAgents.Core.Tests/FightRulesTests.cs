using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class FightRulesTests
    {
        private static readonly HeldWeapon BowWithArrows = new HeldWeapon("short bow", IsRanged: true, HasAmmo: true);
        private static readonly HeldWeapon BowWithoutArrows = new HeldWeapon("short bow", IsRanged: true, HasAmmo: false);
        private static readonly HeldWeapon Knife = new HeldWeapon("knife", IsRanged: false, HasAmmo: false);

        [Fact]
        public void DraftIsRefusedWhenAlreadyDraftedOrWhenTheGameCannotDraftTheColonist()
        {
            Assert.Equal("you are already drafted", FightRules.DraftRefusal(drafted: true, canBeDrafted: true));
            Assert.Equal("you cannot be drafted", FightRules.DraftRefusal(drafted: false, canBeDrafted: false));
            Assert.Null(FightRules.DraftRefusal(drafted: false, canBeDrafted: true));
        }

        [Fact]
        public void UndraftIsRefusedWhenNotDrafted()
        {
            Assert.Equal("you are not drafted", FightRules.UndraftRefusal(drafted: false));
            Assert.Null(FightRules.UndraftRefusal(drafted: true));
        }

        [Fact]
        public void OnlyARangedWeaponWithAmmoShoots()
        {
            Assert.Equal(AttackStyle.Ranged, FightRules.StyleFor(BowWithArrows));
            Assert.Equal(AttackStyle.Melee, FightRules.StyleFor(BowWithoutArrows));
            Assert.Equal(AttackStyle.Melee, FightRules.StyleFor(Knife));
            Assert.Equal(AttackStyle.Melee, FightRules.StyleFor(null));
        }

        [Fact]
        public void AttackingSaysHowTheColonistFightsAndWhyItIsMelee()
        {
            Assert.Equal("shooting at the Emu at (3,4) with your short bow", FightRules.Attacking(BowWithArrows, "Emu", 3, 4));
            Assert.Equal("attacking the Emu at (3,4) in melee: your short bow has no ammo", FightRules.Attacking(BowWithoutArrows, "Emu", 3, 4));
            Assert.Equal("attacking the Emu at (3,4) in melee", FightRules.Attacking(Knife, "Emu", 3, 4));
            Assert.Equal("attacking the Emu at (3,4) in melee", FightRules.Attacking(null, "Emu", 3, 4));
        }
    }
}
