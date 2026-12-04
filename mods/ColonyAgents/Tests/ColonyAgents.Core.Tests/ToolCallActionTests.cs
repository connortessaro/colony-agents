using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ToolCallActionTests
    {
        private static ColonistAction Made(string name, string arguments, bool personalActionsOnly = false, IReadOnlyList<string>? offeredNames = null)
        {
            bool ok = ToolCallAction.TryMake(new ToolCall(name, arguments), out ColonistAction? action, out string error, personalActionsOnly, offeredNames);
            Assert.True(ok, error);
            return action!;
        }

        private static string ErrorFor(string name, string arguments, bool personalActionsOnly = false, IReadOnlyList<string>? offeredNames = null)
        {
            bool ok = ToolCallAction.TryMake(new ToolCall(name, arguments), out ColonistAction? action, out string error, personalActionsOnly, offeredNames);
            Assert.False(ok);
            Assert.Null(action);
            return error;
        }

        [Fact]
        public void EveryToolMapsToItsAction()
        {
            Assert.Equal(new GoTo(62, 94), Made("goto", @"{""x"":62,""z"":94}"));
            Assert.Equal(new Haul("Steel", 60, 95), Made("haul", @"{""label"":""Steel"",""x"":60,""z"":95}"));
            Assert.Equal(new Hunt("Iguana"), Made("hunt", @"{""label"":""Iguana""}"));
            Assert.Equal(new Designate(WorkToMark.Chop, 60, 95), Made("designate", @"{""work"":""chop"",""x"":60,""z"":95}"));
            Assert.Equal(new Designate(WorkToMark.Mine, 1, 2), Made("designate", @"{""work"":""Mine"",""x"":1,""z"":2}"));
            Assert.Equal(new Designate(WorkToMark.Hunt, 1, 2, "hare"), Made("designate", @"{""work"":""hunt"",""label"":""hare"",""x"":1,""z"":2}"));
            Assert.Equal(new Eat(), Made("eat", "{}"));
            Assert.Equal(new Rest(), Made("rest", "{}"));
            Assert.Equal(new Flee(), Made("flee", "{}"));
            Assert.Equal(new KeepGoing(), Made("keep_going", "{}"));
        }

        [Fact]
        public void TextThatIsNotValidUnicodeIsRefusedNotThrown()
        {
            Assert.Equal("hunt arguments hold text that is not valid", ErrorFor("hunt", @"{""label"":""hare \ud800""}"));
        }

        [Fact]
        public void ThreatToolsMapToTheirActions()
        {
            Assert.Equal(new Draft(), Made("draft", "{}"));
            Assert.Equal(new Undraft(), Made("undraft", "{}"));
            Assert.Equal(new Attack("Emu"), Made("attack", @"{""label"":""Emu""}"));
            Assert.Equal(new TakeShelter(), Made("take_shelter", "{}"));
            Assert.Equal("attack needs a label", ErrorFor("attack", "{}"));
        }

        [Fact]
        public void SayMapsToItsAction()
        {
            Assert.Equal(new Say("Anna", "chop the oak"), Made("say", @"{""to"":""Anna"",""text"":""chop the oak""}"));
            Assert.Equal("say needs to (a colonist name) and text", ErrorFor("say", @"{""to"":""Anna""}"));
            Assert.Equal("say needs to (a colonist name) and text", ErrorFor("say", @"{""text"":""hello""}"));
        }

        [Fact]
        public void EquipAndWearMapToTheirActions()
        {
            Assert.Equal(new Equip("Revolver"), Made("equip", @"{""label"":""Revolver""}"));
            Assert.Equal(new Wear("Parka"), Made("wear", @"{""label"":""Parka""}"));
            Assert.Equal("equip needs a label", ErrorFor("equip", "{}"));
            Assert.Equal("wear needs a label", ErrorFor("wear", "{}"));
        }

        [Fact]
        public void LookSoilAndStartFarmMapToTheirActions()
        {
            Assert.Equal(new LookSoil(), Made("look_soil", "{}"));
            Assert.Equal(new StartFarm(), Made("start_farm", "{}"));
        }

        [Fact]
        public void EveryToolInTheToolListIsKnownToTheMapper()
        {
            foreach (string name in ActionTools.Names())
            {
                ToolCallAction.TryMake(new ToolCall(name, "{}"), out ColonistAction? _, out string error);
                Assert.DoesNotContain("unknown tool", error);
            }
        }

        [Fact]
        public void WithOnlyPersonalActionsOnDesignateIsRefusedAndHaulStillMaps()
        {
            Assert.Equal("designate is not offered while only personal actions are on", ErrorFor("designate", @"{""work"":""chop"",""x"":127,""z"":114}", personalActionsOnly: true));
            Assert.Equal(new Haul("Steel", 60, 95), Made("haul", @"{""label"":""Steel"",""x"":60,""z"":95}", personalActionsOnly: true));
        }

        [Fact]
        public void WithOnlyPersonalActionsOnEveryToolOutsideTheSevenIsRefused()
        {
            foreach (string name in ActionTools.Names().Where(name => !ActionTools.IsPersonalAction(name)))
                Assert.Equal(name + " is not offered while only personal actions are on", ErrorFor(name, "{}", personalActionsOnly: true));
        }

        [Fact]
        public void WithOnlyPersonalActionsOffDesignateMapsAsBefore()
        {
            Assert.Equal(new Designate(WorkToMark.Chop, 127, 114), Made("designate", @"{""work"":""chop"",""x"":127,""z"":114}"));
        }

        [Fact]
        public void WithOfferedNamesAToolOutsideTheListIsRefusedWithWhatItNeeds()
        {
            string[] offered = { "goto", "eat", "keep_going" };

            Assert.Equal("hunt is not offered now: a ranged weapon in your hands and a wild animal in sight", ErrorFor("hunt", @"{""label"":""Hare""}", offeredNames: offered));
            Assert.Equal("equip is not offered now: a weapon in sight", ErrorFor("equip", @"{""label"":""Revolver""}", offeredNames: offered));
        }

        [Fact]
        public void WithOfferedNamesAnOfferedToolMapsAsBefore()
        {
            string[] offered = { "goto", "eat", "keep_going" };

            Assert.Equal(new GoTo(62, 94), Made("goto", @"{""x"":62,""z"":94}", offeredNames: offered));
            Assert.Equal(new Eat(), Made("eat", "{}", offeredNames: offered));
            Assert.Equal(new KeepGoing(), Made("keep_going", "{}", offeredNames: offered));
            Assert.Equal("goto needs integer x and z", ErrorFor("goto", @"{""x"":1}", offeredNames: offered));
        }

        [Fact]
        public void WithOfferedNamesEveryToolWithANeedIsRefusedWithThatNeed()
        {
            foreach (string name in ActionTools.Names().Where(name => OfferedTools.Need(name) != ""))
                Assert.Equal(name + " is not offered now: " + OfferedTools.Need(name), ErrorFor(name, "{}", offeredNames: Array.Empty<string>()));
        }

        [Fact]
        public void WithOfferedNamesAnUnknownToolStillSaysItIsUnknown()
        {
            string[] offered = { "goto" };

            Assert.StartsWith("unknown tool \"dance\"", ErrorFor("dance", "{}", offeredNames: offered));
        }

        [Fact]
        public void NumbersGivenAsTextAreAccepted()
        {
            Assert.Equal(new GoTo(62, 94), Made("goto", @"{""x"":""62"",""z"":""94""}"));
        }

        [Fact]
        public void EmptyArgumentsAreTreatedAsAnEmptyObject()
        {
            Assert.Equal(new Eat(), Made("eat", ""));
        }

        [Fact]
        public void MissingOrWrongArgumentsSayWhatTheToolNeeds()
        {
            Assert.Equal("goto needs integer x and z", ErrorFor("goto", @"{""x"":1}"));
            Assert.Equal("goto needs integer x and z", ErrorFor("goto", @"{""x"":1.5,""z"":2}"));
            Assert.Equal("haul needs a label and integer x and z", ErrorFor("haul", @"{""label"":"""",""x"":1,""z"":2}"));
            Assert.Equal("hunt needs a label", ErrorFor("hunt", "{}"));
            Assert.Equal("designate needs work (chop, harvest, hunt or mine) and integer x and z", ErrorFor("designate", @"{""work"":""build"",""x"":1,""z"":2}"));
            Assert.Equal("designate needs work (chop, harvest, hunt or mine) and integer x and z", ErrorFor("designate", @"{""work"":""chop""}"));
            Assert.Equal("designate hunt needs label, the animal's label exactly as written in the text", ErrorFor("designate", @"{""work"":""hunt"",""x"":1,""z"":2}"));
        }

        [Fact]
        public void NoteIsNoLongerATool()
        {
            Assert.StartsWith("unknown tool", ErrorFor("note", @"{""text"":""chop trees""}"));
        }

        [Fact]
        public void RidersDoNotChangeTheAction()
        {
            Assert.Equal(new Eat(), Made("eat", @"{""thought"":""I am hungry."",""plan"":""eat, then chop"",""about_me"":""I like food.""}"));
            Assert.Equal(new GoTo(3, 4), Made("goto", @"{""thought"":""I walk."",""x"":3,""z"":4}"));
        }

        [Fact]
        public void AMissingThoughtDoesNotRefuseTheAction()
        {
            Assert.Equal(new Eat(), Made("eat", "{}"));
            Assert.Equal(new Eat(), Made("eat", @"{""thought"":""""}"));
        }

        [Fact]
        public void ArgumentsThatAreNotJsonAreRefused()
        {
            Assert.Equal("goto arguments are not JSON", ErrorFor("goto", "x=1"));
        }

        [Fact]
        public void UnknownToolListsTheKnownOnes()
        {
            Assert.Equal("unknown tool \"dance\". Known: " + string.Join(", ", ActionTools.Names()), ErrorFor("dance", "{}"));
        }

        [Fact]
        public void BuildAndZoneMapToTheirActions()
        {
            Assert.Equal(new PlaceBuilding(BuildingKind.Campfire, 60, 95), Made("build", @"{""what"":""campfire"",""x"":60,""z"":95}"));
            Assert.Equal(new PlaceBuilding(BuildingKind.CraftingSpot, 1, 2), Made("build", @"{""what"":""crafting spot"",""x"":1,""z"":2}"));
            Assert.Equal(new PlaceZone(ZoneKind.Stockpile, 1, 2, 5, 6), Made("zone", @"{""kind"":""stockpile"",""x"":1,""z"":2,""x2"":5,""z2"":6}"));
        }

        [Fact]
        public void BuildAndZoneWithMissingArgumentsSayWhatTheyNeed()
        {
            Assert.Equal("build needs what (campfire, crafting_spot, sleeping_spot, butcher_spot, wall or door) and integer x and z", ErrorFor("build", @"{""what"":""turret"",""x"":1,""z"":2}"));
            Assert.Equal("zone needs a kind (stockpile or growing) and integer x, z, x2 and z2", ErrorFor("zone", @"{""kind"":""growing"",""x"":1,""z"":2}"));
        }

        [Fact]
        public void BillAndWorkMapToTheirActions()
        {
            Assert.Equal(new QueueBill("cook simple meal", "Campfire"), Made("bill", @"{""recipe"":""cook simple meal"",""bench"":""Campfire""}"));
            Assert.Equal(new QueueBill("cook simple meal", "Campfire", 10), Made("bill", @"{""recipe"":""cook simple meal"",""bench"":""Campfire"",""keep"":10}"));
            Assert.Equal(new SetWorkPriority("Cooking", 1), Made("work", @"{""type"":""Cooking"",""priority"":1}"));
            Assert.Equal(new SetWorkPriority("Mining", 0), Made("work", @"{""type"":""Mining"",""priority"":""0""}"));
        }

        [Fact]
        public void BillAndWorkWithMissingOrWrongArgumentsSayWhatTheyNeed()
        {
            Assert.Equal("bill needs a recipe and a bench", ErrorFor("bill", @"{""recipe"":""cook simple meal""}"));
            Assert.Equal("bill needs a recipe and a bench", ErrorFor("bill", @"{""recipe"":"" "",""bench"":""Campfire""}"));
            Assert.Equal("bill needs a recipe, a bench, and keep as a whole number of at least 1", ErrorFor("bill", @"{""recipe"":""cook simple meal"",""bench"":""Campfire"",""keep"":0}"));
            Assert.Equal("work needs a type and an integer priority from 0 to 4", ErrorFor("work", @"{""type"":""Cooking"",""priority"":5}"));
            Assert.Equal("work needs a type and an integer priority from 0 to 4", ErrorFor("work", @"{""type"":""Cooking"",""priority"":-1}"));
            Assert.Equal("work needs a type and an integer priority from 0 to 4", ErrorFor("work", @"{""priority"":1}"));
        }
    }
}
