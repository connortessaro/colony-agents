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
            var state = new ColonyState(Tick: 182500, Meals: 7, Medicine: 3, Silver: 250, Wood: 410, Steel: 95);

            using JsonDocument parsed = JsonDocument.Parse(state.JsonText());
            JsonElement root = parsed.RootElement;

            Assert.Equal(182500, root.GetProperty("tick").GetInt32());
            Assert.Equal(7, root.GetProperty("meals").GetInt32());
            Assert.Equal(3, root.GetProperty("medicine").GetInt32());
            Assert.Equal(250, root.GetProperty("silver").GetInt32());
            Assert.Equal(410, root.GetProperty("wood").GetInt32());
            Assert.Equal(95, root.GetProperty("steel").GetInt32());
        }

        [Fact]
        public void ZeroCountsAreWrittenNotLeftOut()
        {
            var state = new ColonyState(Tick: 2500, Meals: 0, Medicine: 0, Silver: 0, Wood: 0, Steel: 0);

            using JsonDocument parsed = JsonDocument.Parse(state.JsonText());

            Assert.Equal(0, parsed.RootElement.GetProperty("meals").GetInt32());
            Assert.Equal(6, parsed.RootElement.EnumerateObject().Count());
        }
    }
}
