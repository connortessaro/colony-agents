using System.Linq;
using System.Text.Json;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ColonyStateTests
    {
        [Fact]
        public void TheJsonTextCarriesTheTickAndEveryCount()
        {
            var state = new ColonyState(Tick: 182500, UsableMeals: 7, Medicine: 3, Silver: 250, Wood: 410, Steel: 95, GrowingCells: 140, CropsSown: 62);

            using JsonDocument parsed = JsonDocument.Parse(state.JsonText());
            JsonElement root = parsed.RootElement;

            Assert.Equal(182500, root.GetProperty("tick").GetInt32());
            Assert.Equal(7, root.GetProperty("usableMeals").GetInt32());
            Assert.Equal(3, root.GetProperty("medicine").GetInt32());
            Assert.Equal(250, root.GetProperty("silver").GetInt32());
            Assert.Equal(410, root.GetProperty("wood").GetInt32());
            Assert.Equal(95, root.GetProperty("steel").GetInt32());
            Assert.Equal(140, root.GetProperty("growingCells").GetInt32());
            Assert.Equal(62, root.GetProperty("cropsSown").GetInt32());
        }

        [Fact]
        public void ZeroCountsAreWrittenNotLeftOut()
        {
            var state = new ColonyState(Tick: 2500, UsableMeals: 0, Medicine: 0, Silver: 0, Wood: 0, Steel: 0, GrowingCells: 0, CropsSown: 0);

            using JsonDocument parsed = JsonDocument.Parse(state.JsonText());

            Assert.Equal(0, parsed.RootElement.GetProperty("usableMeals").GetInt32());
            Assert.Equal(0, parsed.RootElement.GetProperty("activeThreats").GetInt32());
            Assert.Equal(0, parsed.RootElement.GetProperty("burningCells").GetInt32());
            Assert.Equal(0, parsed.RootElement.GetProperty("colonists").GetArrayLength());
            Assert.Equal(0, parsed.RootElement.GetProperty("roofedBedrooms").GetInt32());
            Assert.Equal(0, parsed.RootElement.GetProperty("mealBills").GetInt32());
            Assert.Equal(0, parsed.RootElement.GetProperty("deaths").GetArrayLength());
            Assert.Equal(15, parsed.RootElement.EnumerateObject().Count());
        }

        [Fact]
        public void TheJsonTextCountsTheThreatsAndTheFiresOnTheHomeMap()
        {
            var state = new ColonyState(Tick: 2500, UsableMeals: 0, Medicine: 0, Silver: 0, Wood: 0, Steel: 0, GrowingCells: 0, CropsSown: 0) { ActiveThreats = 3, BurningCells = 11 };

            using JsonDocument parsed = JsonDocument.Parse(state.JsonText());

            Assert.Equal(3, parsed.RootElement.GetProperty("activeThreats").GetInt32());
            Assert.Equal(11, parsed.RootElement.GetProperty("burningCells").GetInt32());
        }

        [Fact]
        public void TheJsonTextCarriesEachColonistsCondition()
        {
            var state = new ColonyState(Tick: 2500, UsableMeals: 0, Medicine: 0, Silver: 0, Wood: 0, Steel: 0, GrowingCells: 0, CropsSown: 0)
            {
                Colonists = new[]
                {
                    new ColonistCondition(Name: "Ann", Downed: true, Drafted: false, MentalState: "", UntendedWounds: 2),
                    new ColonistCondition(Name: "Pete", Downed: false, Drafted: true, MentalState: "sad wandering", UntendedWounds: 0),
                },
            };

            using JsonDocument parsed = JsonDocument.Parse(state.JsonText());
            JsonElement[] colonists = parsed.RootElement.GetProperty("colonists").EnumerateArray().ToArray();

            Assert.Equal(new[] { "Ann", "Pete" }, colonists.Select(colonist => colonist.GetProperty("name").GetString()));
            Assert.True(colonists[0].GetProperty("downed").GetBoolean());
            Assert.Equal(2, colonists[0].GetProperty("untendedWounds").GetInt32());
            Assert.True(colonists[1].GetProperty("drafted").GetBoolean());
            Assert.Equal("sad wandering", colonists[1].GetProperty("mentalState").GetString());
            Assert.Equal("", colonists[0].GetProperty("mentalState").GetString());
        }

        [Fact]
        public void TheJsonTextCarriesEachColonistsHunger()
        {
            var state = new ColonyState(Tick: 2500, UsableMeals: 0, Medicine: 0, Silver: 0, Wood: 0, Steel: 0, GrowingCells: 0, CropsSown: 0)
            {
                Colonists = new[] { new ColonistCondition(Name: "Ann", Downed: false, Drafted: false, MentalState: "", UntendedWounds: 0) { Hunger = "UrgentlyHungry" } },
            };

            using JsonDocument parsed = JsonDocument.Parse(state.JsonText());

            Assert.Equal("UrgentlyHungry", parsed.RootElement.GetProperty("colonists")[0].GetProperty("hunger").GetString());
        }

        [Fact]
        public void TheJsonTextCountsRoofedBedroomsAndMealBillsAndNamesEachDeadColonistWithTheCause()
        {
            var state = new ColonyState(Tick: 2500, UsableMeals: 0, Medicine: 0, Silver: 0, Wood: 0, Steel: 0, GrowingCells: 0, CropsSown: 0)
            {
                RoofedBedrooms = 2,
                MealBills = 1,
                Deaths = new[] { new ColonistDeath("Shad", DeathCause.Hunger), new ColonistDeath("Anna", DeathCause.Cold), new ColonistDeath("Stanley", DeathCause.Other) },
            };

            using JsonDocument parsed = JsonDocument.Parse(state.JsonText());
            JsonElement[] deaths = parsed.RootElement.GetProperty("deaths").EnumerateArray().ToArray();

            Assert.Equal(2, parsed.RootElement.GetProperty("roofedBedrooms").GetInt32());
            Assert.Equal(1, parsed.RootElement.GetProperty("mealBills").GetInt32());
            Assert.Equal(new[] { ("Shad", "hunger"), ("Anna", "cold"), ("Stanley", "other") }, deaths.Select(death => (death.GetProperty("name").GetString()!, death.GetProperty("cause").GetString()!)));
        }

        [Fact]
        public void TheJsonTextSaysWhyTheMindsStoppedInThisGame()
        {
            var running = new ColonyState(Tick: 2500, UsableMeals: 0, Medicine: 0, Silver: 0, Wood: 0, Steel: 0, GrowingCells: 0, CropsSown: 0);
            var stopped = running with { MindsStoppedBecause = "the service refused the key (HTTP 401)" };

            using JsonDocument runningJson = JsonDocument.Parse(running.JsonText());
            using JsonDocument stoppedJson = JsonDocument.Parse(stopped.JsonText());

            Assert.Equal("", runningJson.RootElement.GetProperty("mindsStoppedBecause").GetString());
            Assert.Equal("the service refused the key (HTTP 401)", stoppedJson.RootElement.GetProperty("mindsStoppedBecause").GetString());
        }
    }
}
