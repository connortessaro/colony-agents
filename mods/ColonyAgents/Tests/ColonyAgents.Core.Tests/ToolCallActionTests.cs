using System.Collections.Generic;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ToolCallActionTests
    {
        private static ColonistAction Made(string name, string arguments)
        {
            return MadeFrom(name, arguments, ActionTools.Names());
        }

        private static ColonistAction OrderMade(string name, string arguments)
        {
            return MadeFrom(name, arguments, ActionTools.OverseerNames());
        }

        private static ColonistAction MadeFrom(string name, string arguments, IReadOnlyList<string> offeredNames)
        {
            bool ok = ToolCallAction.TryMake(new ToolCall(name, arguments), offeredNames, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return action!;
        }

        private static string ErrorFor(string name, string arguments)
        {
            return ErrorFrom(name, arguments, ActionTools.Names());
        }

        private static string OrderErrorFor(string name, string arguments)
        {
            return ErrorFrom(name, arguments, ActionTools.OverseerNames());
        }

        private static string ErrorFrom(string name, string arguments, IReadOnlyList<string> offeredNames)
        {
            bool ok = ToolCallAction.TryMake(new ToolCall(name, arguments), offeredNames, out ColonistAction? action, out string error);
            Assert.False(ok);
            Assert.Null(action);
            return error;
        }

        private static string ErrorOrNothing(string name, IReadOnlyList<string> offeredNames)
        {
            ToolCallAction.TryMake(new ToolCall(name, "{}"), offeredNames, out ColonistAction? _, out string error);
            return error;
        }

        [Fact]
        public void NeedToolsMapToTheirActions()
        {
            Assert.Equal(new Eat(), Made("eat", "{}"));
            Assert.Equal(new Rest(), Made("rest", "{}"));
            Assert.Equal(new Flee(), Made("flee", "{}"));
            Assert.Equal(new KeepGoing(), Made("keep_going", "{}"));
        }

        [Fact]
        public void TextThatIsNotValidUnicodeIsRefusedNotThrown()
        {
            Assert.Equal("attack arguments hold text that is not valid", ErrorFor("attack", @"{""label"":""hare \ud800""}"));
        }

        [Fact]
        public void ThreatToolsMapToTheirActions()
        {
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
        public void EveryToolInTheToolListIsKnownToTheMapper()
        {
            foreach (string name in ActionTools.Names())
                Assert.DoesNotContain("unknown tool", ErrorOrNothing(name, ActionTools.Names()));
        }

        [Fact]
        public void EveryOverseerToolIsKnownToTheMapper()
        {
            foreach (string name in ActionTools.OverseerNames())
                Assert.DoesNotContain("unknown tool", ErrorOrNothing(name, ActionTools.OverseerNames()));
        }

        [Fact]
        public void AToolOutsideTheOfferedTableIsRefusedAsUnknownAndTheRefusalListsTheTable()
        {
            Assert.Equal(
                "unknown tool \"eat\". Known: " + string.Join(", ", ActionTools.OverseerNames()),
                OrderErrorFor("eat", "{}"));
            Assert.Equal(
                "unknown tool \"set_work\". Known: " + string.Join(", ", ActionTools.Names()),
                ErrorFor("set_work", @"{""colonist"":""Anna"",""type"":""Cooking"",""priority"":1}"));
        }

        [Fact]
        public void AColonistCannotCallAnOverseerTool()
        {
            foreach (string name in ActionTools.OverseerNames())
                Assert.StartsWith("unknown tool \"" + name + "\"", ErrorFor(name, "{}"));
        }

        [Fact]
        public void NumbersGivenAsTextAreAccepted()
        {
            Assert.Equal(new PlaceZone(ZoneKind.Growing, 1, 2, 5, 6), OrderMade("zone", @"{""kind"":""growing"",""x"":""1"",""z"":""2"",""x2"":""5"",""z2"":""6""}"));
            Assert.Equal(new SetColonistWork("Anna", "Mining", 0), OrderMade("set_work", @"{""colonist"":""Anna"",""type"":""Mining"",""priority"":""0""}"));
        }

        [Fact]
        public void EmptyArgumentsAreTreatedAsAnEmptyObject()
        {
            Assert.Equal(new Eat(), Made("eat", ""));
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
            Assert.Equal(new Attack("Emu"), Made("attack", @"{""thought"":""It bit me."",""label"":""Emu""}"));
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
            Assert.Equal("attack arguments are not JSON", ErrorFor("attack", "label=Emu"));
        }

        [Fact]
        public void UnknownToolListsTheKnownOnes()
        {
            Assert.Equal("unknown tool \"dance\". Known: " + string.Join(", ", ActionTools.Names()), ErrorFor("dance", "{}"));
        }

        [Fact]
        public void DesignateMapsToItsOrder()
        {
            Assert.Equal(new Designate(WorkToMark.Chop, 60, 95), OrderMade("designate", @"{""work"":""chop"",""x"":60,""z"":95}"));
            Assert.Equal(new Designate(WorkToMark.Mine, 1, 2), OrderMade("designate", @"{""work"":""Mine"",""x"":1,""z"":2}"));
            Assert.Equal(new Designate(WorkToMark.Hunt, 1, 2, "hare"), OrderMade("designate", @"{""work"":""hunt"",""label"":""hare"",""x"":1,""z"":2}"));
        }

        [Fact]
        public void DesignateWithMissingOrWrongArgumentsSaysWhatItNeeds()
        {
            Assert.Equal("designate needs work (chop, harvest, hunt or mine) and integer x and z", OrderErrorFor("designate", @"{""work"":""build"",""x"":1,""z"":2}"));
            Assert.Equal("designate needs work (chop, harvest, hunt or mine) and integer x and z", OrderErrorFor("designate", @"{""work"":""chop""}"));
            Assert.Equal("designate needs work (chop, harvest, hunt or mine) and integer x and z", OrderErrorFor("designate", @"{""work"":""chop"",""x"":1.5,""z"":2}"));
            Assert.Equal("designate hunt needs label, the animal's label exactly as written in the text", OrderErrorFor("designate", @"{""work"":""hunt"",""x"":1,""z"":2}"));
        }

        [Fact]
        public void BuildZoneAndStartFarmMapToTheirOrders()
        {
            Assert.Equal(new PlaceBuilding(BuildingKind.Campfire, 60, 95), OrderMade("build", @"{""what"":""campfire"",""x"":60,""z"":95}"));
            Assert.Equal(new PlaceBuilding(BuildingKind.CraftingSpot, 1, 2), OrderMade("build", @"{""what"":""crafting spot"",""x"":1,""z"":2}"));
            Assert.Equal(new PlaceZone(ZoneKind.Stockpile, 1, 2, 5, 6), OrderMade("zone", @"{""kind"":""stockpile"",""x"":1,""z"":2,""x2"":5,""z2"":6}"));
            Assert.Equal(new StartFarm(), OrderMade("start_farm", "{}"));
        }

        [Fact]
        public void BuildAndZoneWithMissingArgumentsSayWhatTheyNeed()
        {
            Assert.Equal("build needs what (campfire, crafting_spot, sleeping_spot, butcher_spot, wall or door) and integer x and z", OrderErrorFor("build", @"{""what"":""turret"",""x"":1,""z"":2}"));
            Assert.Equal("zone needs a kind (stockpile or growing) and integer x, z, x2 and z2", OrderErrorFor("zone", @"{""kind"":""growing"",""x"":1,""z"":2}"));
        }

        [Fact]
        public void BuildRoomMapsToItsOrderAndNamesWhatIsMissing()
        {
            Assert.Equal(new PlaceRoom(10, 20, 3, 4), OrderMade("build_room", @"{""x"":10,""z"":20,""width"":3,""depth"":""4""}"));
            Assert.Contains("depth", OrderErrorFor("build_room", @"{""x"":10,""z"":20,""width"":3}"));
        }

        [Fact]
        public void BillMapsToItsOrder()
        {
            Assert.Equal(new QueueBill("cook simple meal", "Campfire"), OrderMade("bill", @"{""recipe"":""cook simple meal"",""bench"":""Campfire""}"));
            Assert.Equal(new QueueBill("cook simple meal", "Campfire", 10), OrderMade("bill", @"{""recipe"":""cook simple meal"",""bench"":""Campfire"",""keep"":10}"));
        }

        [Fact]
        public void BillWithKeepZeroStopsTheBill()
        {
            Assert.Equal(new StopBill("make stone arrows x10", "Crafting spot"), OrderMade("bill", @"{""recipe"":""make stone arrows x10"",""bench"":""Crafting spot"",""keep"":0}"));
        }

        [Fact]
        public void BillAndSetWorkWithMissingOrWrongArgumentsSayWhatTheyNeed()
        {
            Assert.Equal("bill needs a recipe and a bench", OrderErrorFor("bill", @"{""recipe"":""cook simple meal""}"));
            Assert.Equal("bill needs a recipe and a bench", OrderErrorFor("bill", @"{""recipe"":"" "",""bench"":""Campfire""}"));
            Assert.Contains("keep", OrderErrorFor("bill", @"{""recipe"":""cook simple meal"",""bench"":""Campfire"",""keep"":-1}"));
            Assert.Equal("set_work needs a colonist, a type and an integer priority from 0 to 4", OrderErrorFor("set_work", @"{""colonist"":""Anna"",""type"":""Cooking"",""priority"":5}"));
            Assert.Equal("set_work needs a colonist, a type and an integer priority from 0 to 4", OrderErrorFor("set_work", @"{""colonist"":""Anna"",""type"":""Cooking"",""priority"":-1}"));
            Assert.Equal("set_work needs a colonist, a type and an integer priority from 0 to 4", OrderErrorFor("set_work", @"{""colonist"":""Anna"",""priority"":1}"));
        }
    }
}
