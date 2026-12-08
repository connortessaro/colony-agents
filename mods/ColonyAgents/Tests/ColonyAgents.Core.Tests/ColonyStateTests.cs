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
            Assert.Equal(10, parsed.RootElement.EnumerateObject().Count());
        }

        [Fact]
        public void TheJsonTextSaysWhetherTheOverseerPlaysOrWhyItStopped()
        {
            var state = new ColonyState(Tick: 2500, UsableMeals: 0, Medicine: 0, Silver: 0, Wood: 0, Steel: 0, GrowingCells: 0, CropsSown: 0)
            {
                Overseer = new StatusView(StatusKind.Stopped, 0, "the model file is missing"),
            };

            using JsonDocument parsed = JsonDocument.Parse(state.JsonText());

            Assert.Equal("stopped", parsed.RootElement.GetProperty("overseerStatus").GetString());
            Assert.Equal("the model file is missing", parsed.RootElement.GetProperty("overseerStopReason").GetString());
        }
    }
}
