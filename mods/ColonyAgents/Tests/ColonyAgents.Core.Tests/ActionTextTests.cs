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
        public void EatRestAndFleeTakeNothing()
        {
            Assert.Equal(new Eat(), Parsed("eat"));
            Assert.Equal(new Rest(), Parsed("rest"));
            Assert.Equal(new Flee(), Parsed("flee"));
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
            Assert.Equal(new Designate(WorkToMark.Hunt, 7, 8), Parsed("designate Hunt 7 8"));
        }

        [Fact]
        public void DesignateWithWrongWorkOrCellSaysWhatItNeeds()
        {
            Assert.Equal("designate needs work and two numbers: designate <chop|harvest|hunt|mine> <x> <z>", ErrorFor("designate build 40 51"));
            Assert.Equal("designate needs work and two numbers: designate <chop|harvest|hunt|mine> <x> <z>", ErrorFor("designate chop 40"));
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
                Assert.Equal(line, ActionText.Format(Parsed(line)));
        }

        [Fact]
        public void SayTakesTheHearerThenTheWords()
        {
            Assert.Equal(new Say("Anna", "let us build a fire"), Parsed("say Anna let us build a fire"));
            Assert.Equal("say needs a colonist name and words: say <name> <text>", ErrorFor("say Anna"));
            Assert.Equal("say Anna let us build a fire", ActionText.Format(Parsed("say Anna let us build a fire")));
        }

        [Fact]
        public void EquipAndWearTakeTheItemLabelAndFormatBack()
        {
            Assert.Equal(new Equip("Revolver"), Parsed("equip Revolver"));
            Assert.Equal(new Wear("Tribalwear"), Parsed("wear Tribalwear"));
            Assert.Equal("equip needs an item label: equip <label>", ErrorFor("equip"));
            Assert.Equal("wear needs an item label: wear <label>", ErrorFor("wear"));
            foreach (string line in new[] { "equip Assault rifle", "wear Flak vest" })
                Assert.Equal(line, ActionText.Format(Parsed(line)));
        }

        [Fact]
        public void AllowTakesTheItemLabelAndFormatsBack()
        {
            Assert.Equal(new Allow("Steel"), Parsed("allow Steel"));
            Assert.Equal("allow needs an item label: allow <label>", ErrorFor("allow"));
            foreach (string line in new[] { "allow Steel", "allow Simple meal" })
                Assert.Equal(line, ActionText.Format(Parsed(line)));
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
            Assert.Equal("unknown action \"dance\". Known: goto, haul, eat, rest, flee, hunt, designate, build, zone, bill, work, draft, undraft, attack, take_shelter, say, equip, wear, allow", ErrorFor("dance 1 2"));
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
            Assert.Equal("goto 62 94", ActionText.Format(new GoTo(62, 94)));
            Assert.Equal("haul Slate chunk 56 85", ActionText.Format(new Haul("Slate chunk", 56, 85)));
            Assert.Equal("hunt Iguana", ActionText.Format(new Hunt("Iguana")));
            Assert.Equal("designate mine 3 4", ActionText.Format(new Designate(WorkToMark.Mine, 3, 4)));
            Assert.Equal("eat", ActionText.Format(new Eat()));
            Assert.Equal("rest", ActionText.Format(new Rest()));
            Assert.Equal("flee", ActionText.Format(new Flee()));
            Assert.Equal("keep going", ActionText.Format(new KeepGoing()));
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
            Assert.Equal("build crafting_spot 3 4", ActionText.Format(new PlaceBuilding(BuildingKind.CraftingSpot, 3, 4)));
            Assert.Equal("build needs what and two numbers: build <campfire|crafting_spot|sleeping_spot|butcher_spot|wall|door> <x> <z>", ErrorFor("build turret 40 51"));
        }

        [Fact]
        public void ZoneTakesTheKindThenTwoCornersAndFormatsBack()
        {
            Assert.Equal(new PlaceZone(ZoneKind.Growing, 1, 2, 5, 6), Parsed("zone growing 1 2 5 6"));
            Assert.Equal("zone stockpile 1 2 5 6", ActionText.Format(new PlaceZone(ZoneKind.Stockpile, 1, 2, 5, 6)));
            Assert.Equal("zone needs a kind and four numbers: zone <stockpile|growing> <x> <z> <x2> <z2>", ErrorFor("zone stockpile 1 2"));
        }

        [Fact]
        public void BillTakesTheRecipeThenAtThenTheBenchAndFormatsBack()
        {
            Assert.Equal(new QueueBill("cook simple meal", "Campfire"), Parsed("bill cook simple meal at Campfire"));
            Assert.Equal(new QueueBill("make short bow", "Crafting spot"), Parsed("bill make short bow at Crafting spot"));
            Assert.Equal("bill make tribalwear at Crafting spot", ActionText.Format(new QueueBill("make tribalwear", "Crafting spot")));
            Assert.Equal("bill needs a recipe and a bench: bill <recipe> at <bench>", ErrorFor("bill cook simple meal"));
            Assert.Equal("bill needs a recipe and a bench: bill <recipe> at <bench>", ErrorFor("bill at Campfire"));
        }

        [Fact]
        public void WorkTakesTheWorkTypeThenThePriorityAndFormatsBack()
        {
            Assert.Equal(new SetWorkPriority("Cooking", 1), Parsed("work Cooking 1"));
            Assert.Equal(new SetWorkPriority("plant cutting", 0), Parsed("work plant cutting 0"));
            Assert.Equal("work Cooking 2", ActionText.Format(new SetWorkPriority("Cooking", 2)));
            Assert.Equal("work needs a work type and a priority from 0 to 4: work <type> <priority>", ErrorFor("work Cooking 5"));
            Assert.Equal("work needs a work type and a priority from 0 to 4: work <type> <priority>", ErrorFor("work Cooking"));
        }
    }
}
