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
        public void GoToTakesTwoCellNumbers()
        {
            Assert.Equal(new GoTo(62, 96), Parsed("goto 62 96"));
        }

        [Fact]
        public void HaulTakesTheThingLabelThenItsCell()
        {
            Assert.Equal(new Haul("Steel", 60, 95), Parsed("haul Steel 60 95"));
        }

        [Fact]
        public void HaulLabelMayHaveSeveralWords()
        {
            Assert.Equal(new Haul("Slate chunk", 56, 85), Parsed("haul Slate chunk 56 85"));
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
        public void HuntTakesTheAnimalLabel()
        {
            Assert.Equal(new Hunt("Iguana"), Parsed("hunt Iguana"));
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
        public void DraftUndraftAttackAndTakeShelterAreRead()
        {
            Assert.Equal(new Draft(), Parsed("draft"));
            Assert.Equal(new Undraft(), Parsed("undraft"));
            Assert.Equal(new Attack("Wild boar"), Parsed("attack Wild boar"));
            Assert.Equal(new TakeShelter(), Parsed("take_shelter"));
            Assert.Equal("attack needs a creature label: attack <label>", ErrorFor("attack"));
            Assert.Equal("draft takes nothing after it", ErrorFor("draft now"));
        }

        [Fact]
        public void DraftUndraftAttackAndTakeShelterAreWrittenAsTheyAreRead()
        {
            foreach (string line in new[] { "draft", "undraft", "attack Wild boar", "take_shelter" })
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
        public void LookSoilAndStartFarmTakeNothingAndFormatBack()
        {
            Assert.Equal(new LookSoil(), Parsed("look_soil"));
            Assert.Equal(new StartFarm(), Parsed("start_farm"));
            foreach (string line in new[] { "look_soil", "start_farm" })
                Assert.Equal(line, Parsed(line).Line);
        }

        [Fact]
        public void VerbIsCaseInsensitiveAndExtraSpacesAreIgnored()
        {
            Assert.Equal(new GoTo(1, 2), Parsed("  GoTo   1   2  "));
        }

        [Fact]
        public void EmptyLineSaysThereIsNoAction()
        {
            Assert.Equal("the action is empty", ErrorFor("   "));
        }

        [Fact]
        public void UnknownVerbListsTheKnownOnes()
        {
            Assert.Equal("unknown action \"dance\". Known: " + string.Join(", ", ActionTools.Names()), ErrorFor("dance 1 2"));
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
        public void GoToWithoutNumbersSaysWhatItNeeds()
        {
            Assert.Equal("goto needs two numbers: goto <x> <z>", ErrorFor("goto 62"));
            Assert.Equal("goto needs two numbers: goto <x> <z>", ErrorFor("goto here now"));
        }

        [Fact]
        public void HaulWithoutLabelOrCellSaysWhatItNeeds()
        {
            Assert.Equal("haul needs a label and two numbers: haul <label> <x> <z>", ErrorFor("haul 60 95"));
            Assert.Equal("haul needs a label and two numbers: haul <label> <x> <z>", ErrorFor("haul Steel"));
        }

        [Fact]
        public void HuntWithoutLabelSaysWhatItNeeds()
        {
            Assert.Equal("hunt needs an animal label: hunt <label>", ErrorFor("hunt"));
        }

        [Fact]
        public void FormatWritesEveryActionAsAReadableLine()
        {
            Assert.Equal("goto 62 94", new GoTo(62, 94).Line);
            Assert.Equal("haul Slate chunk 56 85", new Haul("Slate chunk", 56, 85).Line);
            Assert.Equal("hunt Iguana", new Hunt("Iguana").Line);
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
        public void WorkTakesTheWorkTypeThenThePriorityAndFormatsBack()
        {
            Assert.Equal(new SetWorkPriority("Cooking", 1), Parsed("work Cooking 1"));
            Assert.Equal(new SetWorkPriority("plant cutting", 0), Parsed("work plant cutting 0"));
            Assert.Equal("work Cooking 2", new SetWorkPriority("Cooking", 2).Line);
            Assert.Equal("work needs a work type and a priority from 0 to 4: work <type> <priority>", ErrorFor("work Cooking 5"));
            Assert.Equal("work needs a work type and a priority from 0 to 4: work <type> <priority>", ErrorFor("work Cooking"));
        }
    }
}
