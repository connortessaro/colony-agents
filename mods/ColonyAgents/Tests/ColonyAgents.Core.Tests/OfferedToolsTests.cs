using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class OfferedToolsTests
    {
        private static readonly string[] AlwaysOffered = { "goto", "eat", "rest", "designate", "build", "zone", "work", "keep_going" };

        private static SightedThing Seen(string kind)
        {
            return new SightedThing(kind, "Steel", 1, 52, 50);
        }

        private static ColonistFacts ColonistWhoSees(params SightedThing[] inSight)
        {
            return BareColonist() with { InSight = inSight };
        }

        private static ColonistFacts ColonistWithOthers(params OtherColonist[] others)
        {
            return BareColonist() with { OtherColonists = others };
        }

        private static ColonistFacts BareColonist()
        {
            return new ColonistFacts("Anna", 30, 50, 50, "doing nothing", Array.Empty<NeedReading>());
        }

        private static OtherColonist OtherColonistAt(int cellX, int cellZ)
        {
            return new OtherColonist("Shad", cellX, cellZ, "doing nothing");
        }

        private static bool Offers(ColonistFacts colonist, string tool)
        {
            return OfferedTools.Names(colonist, colonist.Colony).Contains(tool);
        }

        [Fact]
        public void HaulIsOfferedForAnItemInSightThatIsNotForbidden()
        {
            Assert.True(Offers(ColonistWhoSees(Seen("item")), "haul"));
            Assert.False(Offers(ColonistWhoSees(Seen("item") with { Forbidden = true }), "haul"));
            Assert.False(Offers(ColonistWhoSees(Seen("tree")), "haul"));
            Assert.False(Offers(ColonistWhoSees(), "haul"));
        }

        [Fact]
        public void HaulIsNotOfferedWhenTheOnlyItemInSightIsInStorage()
        {
            Assert.False(Offers(ColonistWhoSees(Seen("item") with { InStorage = true }), "haul"));
        }

        [Fact]
        public void HaulIsOfferedForAnItemOnTheGroundInSight()
        {
            Assert.True(Offers(ColonistWhoSees(Seen("item")), "haul"));
        }

        [Fact]
        public void HaulIsOfferedWhenAnItemOnTheGroundAndAnItemInStorageAreInSight()
        {
            Assert.True(Offers(ColonistWhoSees(Seen("item") with { InStorage = true }, Seen("item")), "haul"));
        }

        [Fact]
        public void AllowIsOfferedForSomethingForbiddenInSight()
        {
            Assert.True(Offers(ColonistWhoSees(Seen("item") with { Forbidden = true }), "allow"));
            Assert.False(Offers(ColonistWhoSees(Seen("item")), "allow"));
            Assert.False(Offers(ColonistWhoSees(), "allow"));
        }

        [Fact]
        public void EquipIsOfferedForAWeaponInSightThatIsNotForbidden()
        {
            Assert.True(Offers(ColonistWhoSees(Seen("item") with { IsWeapon = true }), "equip"));
            Assert.False(Offers(ColonistWhoSees(Seen("item") with { IsWeapon = true, Forbidden = true }), "equip"));
            Assert.False(Offers(ColonistWhoSees(Seen("item")), "equip"));
            Assert.False(Offers(ColonistWhoSees(), "equip"));
        }

        [Fact]
        public void WearIsOfferedForClothingInSightThatIsNotForbidden()
        {
            Assert.True(Offers(ColonistWhoSees(Seen("item") with { IsApparel = true }), "wear"));
            Assert.False(Offers(ColonistWhoSees(Seen("item") with { IsApparel = true, Forbidden = true }), "wear"));
            Assert.False(Offers(ColonistWhoSees(Seen("item")), "wear"));
            Assert.False(Offers(ColonistWhoSees(), "wear"));
        }

        [Fact]
        public void HuntIsOfferedForARangedWeaponInHandAndAnAnimalInSight()
        {
            Assert.True(Offers(HoldingRangedWeapon(ColonistWhoSees(Seen("animal"))), "hunt"));
            Assert.False(Offers(ColonistWhoSees(Seen("animal")), "hunt"));
            Assert.False(Offers(HoldingRangedWeapon(ColonistWhoSees()), "hunt"));
            Assert.False(Offers(HoldingRangedWeapon(ColonistWhoSees(Seen("hostile"))), "hunt"));
        }

        [Fact]
        public void FleeIsOfferedForAHostileInSight()
        {
            Assert.True(Offers(ColonistWhoSees(Seen("hostile")), "flee"));
            Assert.False(Offers(ColonistWhoSees(Seen("animal")), "flee"));
            Assert.False(Offers(ColonistWhoSees(), "flee"));
        }

        [Fact]
        public void DraftAttackAndTakeShelterAreOfferedForAHostileInSightOrWhenDrafted()
        {
            foreach (string tool in new[] { "draft", "attack", "take_shelter" })
            {
                Assert.True(Offers(ColonistWhoSees(Seen("hostile")), tool));
                Assert.True(Offers(Drafted(ColonistWhoSees()), tool));
                Assert.False(Offers(ColonistWhoSees(Seen("animal")), tool));
            }
        }

        [Fact]
        public void UndraftIsOfferedOnlyWhenDrafted()
        {
            Assert.True(Offers(Drafted(ColonistWhoSees()), "undraft"));
            Assert.False(Offers(ColonistWhoSees(Seen("hostile")), "undraft"));
        }

        [Fact]
        public void BillIsOfferedWhenAMapHasABench()
        {
            var campfire = new BenchReading("Campfire", 51, 50, new[] { "cook simple meal" });
            ColonistFacts colonist = ColonistWhoSees();

            Assert.Contains("bill", OfferedTools.Names(colonist, new ColonyFacts { Benches = new[] { campfire } }));
            Assert.DoesNotContain("bill", OfferedTools.Names(colonist, new ColonyFacts()));
        }

        [Fact]
        public void SayIsOfferedForAnotherFreeColonistWithinTwentyCells()
        {
            Assert.True(Offers(ColonistWithOthers(OtherColonistAt(50, 60)), "say"));
            Assert.True(Offers(ColonistWithOthers(OtherColonistAt(50, 70)), "say"));
            Assert.False(Offers(ColonistWithOthers(OtherColonistAt(50, 71)), "say"));
            Assert.False(Offers(ColonistWithOthers(OtherColonistAt(50, 60) with { Downed = true }), "say"));
            Assert.False(Offers(ColonistWithOthers(OtherColonistAt(50, 60) with { Drafted = true }), "say"));
            Assert.False(Offers(ColonistWithOthers(), "say"));
        }

        [Fact]
        public void SayNeedsOnlyOneFreeColonistNearEnough()
        {
            var downedNearby = OtherColonistAt(50, 60) with { Downed = true };
            var draftedNearby = OtherColonistAt(50, 60) with { Drafted = true };

            Assert.True(Offers(ColonistWithOthers(downedNearby, OtherColonistAt(50, 65)), "say"));
            Assert.True(Offers(ColonistWithOthers(draftedNearby, OtherColonistAt(50, 65)), "say"));
            Assert.False(Offers(ColonistWithOthers(downedNearby, draftedNearby, OtherColonistAt(50, 90)), "say"));
        }

        [Fact]
        public void TheEightAlwaysOfferedToolsAreOfferedWhateverTheFacts()
        {
            ColonistFacts nothing = ColonistWhoSees();
            ColonistFacts onlyTreesBuildingsAndPeople = ColonistWhoSees(Seen("tree"), Seen("building"), Seen("colonist"));

            Assert.Equal(AlwaysOffered, OfferedTools.Names(nothing, new ColonyFacts()));
            Assert.Equal(AlwaysOffered, OfferedTools.Names(onlyTreesBuildingsAndPeople, new ColonyFacts()));
        }

        [Fact]
        public void TheNamesFollowTheOrderOfTheToolList()
        {
            var everything = new ColonistFacts("Anna", 30, 50, 50, "doing nothing", Array.Empty<NeedReading>())
            {
                Drafted = true,
                HoldsRangedWeapon = true,
                InSight = new[]
                {
                    Seen("animal"),
                    Seen("hostile"),
                    Seen("item"),
                    Seen("item") with { Forbidden = true },
                    Seen("item") with { IsWeapon = true },
                    Seen("item") with { IsApparel = true },
                },
                OtherColonists = new[] { OtherColonistAt(50, 60) },
                Colony = new ColonyFacts { Benches = new[] { new BenchReading("Campfire", 51, 50, new[] { "cook simple meal" }) } },
            };
            ColonistFacts itemAndAnimal = ColonistWhoSees(Seen("animal"), Seen("item"));

            Assert.Equal(ActionTools.Names(), OfferedTools.Names(everything, everything.Colony));
            Assert.Equal(
                new[] { "goto", "haul", "eat", "rest", "designate", "build", "zone", "work", "keep_going" },
                OfferedTools.Names(itemAndAnimal, itemAndAnimal.Colony));
        }

        [Fact]
        public void NeedSaysWhatEachMissingToolWants()
        {
            Assert.Equal("an item in sight that is not forbidden", OfferedTools.Need("haul"));
            Assert.Equal("a forbidden item in sight", OfferedTools.Need("allow"));
            Assert.Equal("a weapon in sight", OfferedTools.Need("equip"));
            Assert.Equal("clothing in sight", OfferedTools.Need("wear"));
            Assert.Equal("a ranged weapon in your hands and a wild animal in sight", OfferedTools.Need("hunt"));
            Assert.Equal("a hostile in sight", OfferedTools.Need("flee"));
            Assert.Equal("a hostile in sight, or being drafted", OfferedTools.Need("draft"));
            Assert.Equal("a hostile in sight, or being drafted", OfferedTools.Need("attack"));
            Assert.Equal("a hostile in sight, or being drafted", OfferedTools.Need("take_shelter"));
            Assert.Equal("being drafted", OfferedTools.Need("undraft"));
            Assert.Equal("a bench on the map", OfferedTools.Need("bill"));
            Assert.Equal("another free colonist within " + (int)SpeechRules.MostCellsAway + " cells", OfferedTools.Need("say"));
        }

        [Fact]
        public void NeedIsSilentForTheEightToolsThatAreAlwaysOffered()
        {
            foreach (string tool in AlwaysOffered)
                Assert.Equal("", OfferedTools.Need(tool));

            Assert.Equal(
                ActionTools.Names().Where(tool => !AlwaysOffered.Contains(tool)),
                ActionTools.Names().Where(tool => OfferedTools.Need(tool) != ""));
        }

        [Fact]
        public void UnlocksSaysWhatNineToolsMakePossible()
        {
            Assert.Equal("Unlocks wood from chop, food from harvest, a corpse from hunt and rock from mine.", OfferedTools.Unlocks("designate"));
            Assert.Equal("A campfire unlocks cooking and warmth, a sleeping_spot a bed, a wall and a door a shelter.", OfferedTools.Unlocks("build"));
            Assert.Equal("A stockpile unlocks hauling and a growing zone unlocks crops.", OfferedTools.Unlocks("zone"));
            Assert.Equal("Unlocks meals and crafted goods.", OfferedTools.Unlocks("bill"));
            Assert.Equal("Unlocks the work types you set.", OfferedTools.Unlocks("work"));
            Assert.Equal("Unlocks hunting and attacking at range.", OfferedTools.Unlocks("equip"));
            Assert.Equal("Unlocks warmth and armor.", OfferedTools.Unlocks("wear"));
            Assert.Equal("Unlocks eating, hauling and wearing that item.", OfferedTools.Unlocks("allow"));
            Assert.Equal("Unlocks a corpse to butcher.", OfferedTools.Unlocks("hunt"));
        }

        [Fact]
        public void OnlyNineToolsSayWhatTheyUnlock()
        {
            Assert.Equal(
                new[] { "hunt", "designate", "build", "zone", "bill", "work", "equip", "wear", "allow" },
                ActionTools.Names().Where(tool => OfferedTools.Unlocks(tool) != ""));
        }

        [Fact]
        public void ASightedThingStartsAsNeitherWeaponNorClothingNorForbidden()
        {
            var sighted = new SightedThing("item", "Steel", 1, 52, 50);

            Assert.False(sighted.IsWeapon);
            Assert.False(sighted.IsApparel);
            Assert.False(sighted.Forbidden);
        }

        [Fact]
        public void AColonistStartsWithoutARangedWeaponInHand()
        {
            Assert.False(ColonistWhoSees().HoldsRangedWeapon);
        }

        private static ColonistFacts HoldingRangedWeapon(ColonistFacts colonist)
        {
            return colonist with { HoldsRangedWeapon = true };
        }

        private static ColonistFacts Drafted(ColonistFacts colonist)
        {
            return colonist with { Drafted = true };
        }
    }
}
