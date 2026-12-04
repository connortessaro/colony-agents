using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ActionTextTests
    {
        private static ColonistAction Parsed(string line)
        {
            bool ok = ActionText.TryParse(line, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return action!;
        }

        private static string ErrorFor(string line)
        {
            bool ok = ActionText.TryParse(line, out ColonistAction? action, out string error);
            Assert.False(ok);
            Assert.Null(action);
            return error;
        }

        [Fact]
        public void EatRestFleeAndKeepGoingTakeNothing()
        {
            Assert.Equal(new Eat(), Parsed("eat"));
            Assert.Equal(new Rest(), Parsed("rest"));
            Assert.Equal(new Flee(), Parsed("flee"));
            Assert.Equal(new KeepGoing(), Parsed("keep_going"));
        }

        [Fact]
        public void DesignateTakesTheWorkThenTheCell()
        {
            Assert.Equal(new Designate(WorkToMark.Harvest, 40, 51), Parsed("designate harvest 40 51"));
            Assert.Equal(new Designate(WorkToMark.Hunt, 7, 8, "wild boar"), Parsed("designate Hunt wild boar 7 8"));
            Assert.Equal("designate hunt wild boar 7 8", new Designate(WorkToMark.Hunt, 7, 8, "wild boar").Line);
            Assert.Equal("designate hunt needs the animal's label: designate hunt <label> <x> <z>", ErrorFor("designate hunt 7 8"));
        }

        [Fact]
        public void DesignateWithWrongWorkOrCellSaysWhatItNeeds()
        {
            Assert.Equal("designate needs work and two numbers: designate <chop|harvest|mine> <x> <z>, or designate hunt <label> <x> <z>", ErrorFor("designate build 40 51"));
            Assert.Equal("designate needs work and two numbers: designate <chop|harvest|mine> <x> <z>, or designate hunt <label> <x> <z>", ErrorFor("designate chop 40"));
        }

        [Fact]
        public void UndraftAttackAndTakeShelterAreRead()
        {
            Assert.Equal(new Undraft(), Parsed("undraft"));
            Assert.Equal(new Attack("Wild boar"), Parsed("attack Wild boar"));
            Assert.Equal(new TakeShelter(), Parsed("take_shelter"));
            Assert.Equal("attack needs a creature label: attack <label>", ErrorFor("attack"));
            Assert.Equal("undraft takes nothing after it", ErrorFor("undraft now"));
        }

        [Fact]
        public void UndraftAttackAndTakeShelterAreWrittenAsTheyAreRead()
        {
            foreach (string line in new[] { "undraft", "attack Wild boar", "take_shelter" })
                Assert.Equal(line, Parsed(line).Line);
        }

        [Fact]
        public void SayTakesTheHearerThenTheWords()
        {
            Assert.Equal(new Say("Anna", "let us build a fire"), Parsed("say Anna let us build a fire"));
            Assert.Equal("say needs a colonist name and words: say <name> <text>", ErrorFor("say Anna"));
            Assert.Equal("say Anna let us build a fire", Parsed("say Anna let us build a fire").Line);
        }

        [Fact]
        public void EquipAndWearTakeTheItemLabelAndFormatBack()
        {
            Assert.Equal(new Equip("Revolver"), Parsed("equip Revolver"));
            Assert.Equal(new Wear("Tribalwear"), Parsed("wear Tribalwear"));
            Assert.Equal("equip needs an item label: equip <label>", ErrorFor("equip"));
            Assert.Equal("wear needs an item label: wear <label>", ErrorFor("wear"));
            foreach (string line in new[] { "equip Assault rifle", "wear Flak vest" })
                Assert.Equal(line, Parsed(line).Line);
        }

        [Fact]
        public void StartFarmAndWaitTakeNothingAndFormatBack()
        {
            Assert.Equal(new StartFarm(), Parsed("start_farm"));
            Assert.Equal(new Wait(), Parsed("wait"));
            foreach (string line in new[] { "start_farm", "wait" })
                Assert.Equal(line, Parsed(line).Line);
            Assert.Equal("wait takes nothing after it", ErrorFor("wait a day"));
        }

        [Fact]
        public void VerbIsCaseInsensitiveAndExtraSpacesAreIgnored()
        {
            Assert.Equal(new Attack("Wild boar"), Parsed("  Attack   Wild   boar  "));
        }

        [Fact]
        public void EmptyLineSaysThereIsNoAction()
        {
            Assert.Equal("the action is empty", ErrorFor("   "));
        }

        [Fact]
        public void UnknownVerbListsTheKnownOnes()
        {
            Assert.Equal("unknown action \"dance\". Known: " + string.Join(", ", ActionTools.Names().Concat(ActionTools.OverseerNames())), ErrorFor("dance 1 2"));
        }

        [Fact]
        public void NoteIsNoLongerAnAction()
        {
            Assert.StartsWith("unknown action", ErrorFor("note chop trees"));
        }

        [Fact]
        public void RidersShowThePlanAndTheThoughtInFull()
        {
            string plan = "chop trees " + new string('a', 500);

            string shown = ActionText.FormatRiders(new Riders("I am cold.", plan, "I am a cook."));

            Assert.Contains(plan, shown);
            Assert.Contains("I am cold.", shown);
            Assert.Contains("I am a cook.", shown);
        }

        [Fact]
        public void NoRidersShowNothing()
        {
            Assert.Equal("", ActionText.FormatRiders(new Riders("", "", "")));
        }

        [Fact]
        public void FormatWritesEveryActionAsAReadableLine()
        {
            Assert.Equal("designate mine 3 4", new Designate(WorkToMark.Mine, 3, 4).Line);
            Assert.Equal("eat", new Eat().Line);
            Assert.Equal("rest", new Rest().Line);
            Assert.Equal("flee", new Flee().Line);
            Assert.Equal("keep going", new KeepGoing().Line);
        }

        [Fact]
        public void FormatResultLabelsDoneAndRefused()
        {
            Assert.Equal("Done: walking to (62,94)", ActionText.FormatResult(new Done("walking to (62,94)")));
            Assert.Equal("Refused: you are not tired", ActionText.FormatResult(new Refused("you are not tired")));
        }

        [Fact]
        public void EatRestAndFleeRefuseExtraWords()
        {
            Assert.Equal("eat takes nothing after it", ErrorFor("eat simple meal"));
            Assert.Equal("rest takes nothing after it", ErrorFor("rest now"));
            Assert.Equal("flee takes nothing after it", ErrorFor("flee north"));
        }

        [Fact]
        public void BuildTakesWhatThenTheCellAndFormatsBack()
        {
            Assert.Equal(new PlaceBuilding(BuildingKind.SleepingSpot, 40, 51), Parsed("build sleeping_spot 40 51"));
            Assert.Equal("build crafting_spot 3 4", new PlaceBuilding(BuildingKind.CraftingSpot, 3, 4).Line);
            Assert.Equal("build needs what and two numbers: build <campfire|crafting_spot|sleeping_spot|butcher_spot|wall|door> <x> <z>", ErrorFor("build turret 40 51"));
        }

        [Fact]
        public void BuildRoomTakesTheCornerThenTheInnerSidesAndFormatsBack()
        {
            Assert.Equal(new PlaceRoom(10, 20, 3, 4), Parsed("build_room 10 20 3 4"));
            Assert.Equal("build_room 10 20 3 4", new PlaceRoom(10, 20, 3, 4).Line);
            Assert.Contains("build_room", ErrorFor("build_room 10 20 3"));
            Assert.Contains("build_room", ErrorFor("build_room 10 20 three 4"));
        }

        [Fact]
        public void ZoneTakesTheKindThenTwoCornersAndFormatsBack()
        {
            Assert.Equal(new PlaceZone(ZoneKind.Growing, 1, 2, 5, 6), Parsed("zone growing 1 2 5 6"));
            Assert.Equal("zone stockpile 1 2 5 6", new PlaceZone(ZoneKind.Stockpile, 1, 2, 5, 6).Line);
            Assert.Equal("zone needs a kind and four numbers: zone <stockpile|growing> <x> <z> <x2> <z2>", ErrorFor("zone stockpile 1 2"));
        }

        [Fact]
        public void BillTakesTheRecipeThenAtThenTheBenchAndFormatsBack()
        {
            Assert.Equal(new QueueBill("cook simple meal", "Campfire"), Parsed("bill cook simple meal at Campfire"));
            Assert.Equal(new QueueBill("make short bow", "Crafting spot"), Parsed("bill make short bow at Crafting spot"));
            Assert.Equal("bill make tribalwear at Crafting spot", new QueueBill("make tribalwear", "Crafting spot").Line);
            Assert.Equal(new QueueBill("cook simple meal", "Campfire", 10), Parsed("bill cook simple meal at Campfire keep 10"));
            Assert.Equal("bill cook simple meal at Campfire keep 10", new QueueBill("cook simple meal", "Campfire", 10).Line);
            Assert.Equal("bill needs a recipe and a bench: bill <recipe> at <bench> [keep <count>]", ErrorFor("bill cook simple meal"));
            Assert.Equal("bill needs a recipe and a bench: bill <recipe> at <bench> [keep <count>]", ErrorFor("bill at Campfire"));
        }

        [Fact]
        public void BillWithKeepZeroStopsTheBillAndFormatsBack()
        {
            Assert.Equal(new StopBill("make stone arrows x10", "Crafting spot"), Parsed("bill make stone arrows x10 at Crafting spot keep 0"));
            Assert.Equal("bill make stone arrows x10 at Crafting spot keep 0", new StopBill("make stone arrows x10", "Crafting spot").Line);
        }

        [Fact]
        public void SetWorkTakesTheColonistTheWorkTypeThenThePriorityAndFormatsBack()
        {
            Assert.Equal(new SetColonistWork("Anna", "Cooking", 1), Parsed("set_work Anna Cooking 1"));
            Assert.Equal(new SetColonistWork("Shad", "plant cutting", 0), Parsed("set_work Shad plant cutting 0"));
            Assert.Equal("set_work Anna Cooking 2", new SetColonistWork("Anna", "Cooking", 2).Line);
            Assert.Equal("set_work needs a colonist, a work type and a priority from 0 to 4: set_work <colonist> <type> <priority>", ErrorFor("set_work Anna Cooking 5"));
            Assert.Equal("set_work needs a colonist, a work type and a priority from 0 to 4: set_work <colonist> <type> <priority>", ErrorFor("set_work Cooking 1"));
        }

        [Fact]
        public void ArmTakesTheColonistThenTheWeaponLabelAndFormatsBack()
        {
            Assert.Equal(new ArmColonist("Stanley", "Ruger Redhawk"), Parsed("arm Stanley Ruger Redhawk"));
            Assert.Equal("arm Stanley Ruger Redhawk", new ArmColonist("Stanley", "Ruger Redhawk").Line);
            Assert.StartsWith("arm needs a colonist and a weapon label", ErrorFor("arm Stanley"));
            Assert.StartsWith("arm needs a colonist and a weapon label", ErrorFor("arm"));
        }

        [Fact]
        public void RemovedColonistToolsAreUnknownActions()
        {
            foreach (string line in new[] { "goto 1 2", "haul Steel 1 2", "hunt Hare", "work Cooking 1", "draft", "look_soil" })
                Assert.StartsWith("unknown action", ErrorFor(line));
        }
    }
}
