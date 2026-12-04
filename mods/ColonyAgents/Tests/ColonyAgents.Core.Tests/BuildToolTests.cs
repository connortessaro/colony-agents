using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class BuildToolTests
    {
        private static ColonistAction Parsed(string line)
        {
            bool ok = ActionText.TryParse(line, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return action!;
        }

        private static string LineError(string line)
        {
            Assert.False(ActionText.TryParse(line, out _, out string error));
            return error;
        }

        private static ColonistAction OrderMade(string arguments)
        {
            bool ok = ToolCallAction.TryMake(new ToolCall("build", arguments), ToolSets.Overseer, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return action!;
        }

        private static string OrderError(string arguments)
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("build", arguments), ToolSets.Overseer, out _, out string error));
            return error;
        }

        [Fact]
        public void TheOldOneWordLinesStillParse()
        {
            Assert.Equal(new PlaceBuilding("campfire", 120, 110), Parsed("build campfire 120 110"));
            Assert.Equal(new PlaceBuilding("sleeping_spot", 40, 51), Parsed("build sleeping_spot 40 51"));
        }

        [Fact]
        public void ALabelOfSeveralWordsComesBeforeTheCell()
        {
            Assert.Equal(new PlaceBuilding("passive cooler", 10, 12), Parsed("build passive cooler 10 12"));
            Assert.Equal(new PlaceBuilding("table (2x2)", 10, 12), Parsed("build table (2x2) 10 12"));
        }

        [Fact]
        public void ARotationAndAMaterialMayFollowTheCell()
        {
            Assert.Equal(new PlaceBuilding("bed", 3, 4, Facing.East, "granite blocks"), Parsed("build bed 3 4 east granite blocks"));
            Assert.Equal(new PlaceBuilding("bed", 3, 4, Facing.South), Parsed("build bed 3 4 South"));
            Assert.Equal(new PlaceBuilding("fueled stove", 3, 4, null, "steel"), Parsed("build fueled stove 3 4 steel"));
        }

        [Fact]
        public void TheLineOfAnOrderParsesBackToTheSameOrder()
        {
            var orders = new[]
            {
                new PlaceBuilding("campfire", 1, 2),
                new PlaceBuilding("passive cooler", 1, 2, Facing.West),
                new PlaceBuilding("bed", 1, 2, Facing.North, "granite blocks"),
                new PlaceBuilding("wall", 1, 2, null, "wood"),
            };
            foreach (PlaceBuilding order in orders)
                Assert.Equal(order, Parsed(order.Line));
        }

        [Fact]
        public void ALineWithoutACellNamesTheSyntax()
        {
            string error = LineError("build bed 3");
            Assert.Contains("<x> <z>", error);
            Assert.Contains("north", error);
        }

        [Fact]
        public void TheToolCallCarriesRotationAndMaterial()
        {
            Assert.Equal(new PlaceBuilding("electric stove", 1, 2, Facing.West, "steel"),
                OrderMade(@"{""what"":""electric stove"",""x"":1,""z"":2,""rotation"":""west"",""material"":""steel""}"));
            Assert.Equal(new PlaceBuilding("campfire", 60, 95), OrderMade(@"{""what"":""campfire"",""x"":60,""z"":95}"));
        }

        [Fact]
        public void AnUnknownRotationIsRefusedWithTheFourDirections()
        {
            string error = OrderError(@"{""what"":""bed"",""x"":1,""z"":2,""rotation"":""up""}");
            Assert.Contains("north", error);
            Assert.Contains("west", error);
        }

        [Fact]
        public void AMissingCellIsRefusedNamingWhatIsNeeded()
        {
            string error = OrderError(@"{""what"":""bed"",""x"":1}");
            Assert.Contains("x and z", error);
        }

        [Fact]
        public void RotationAndMaterialAreOptionalInTheSchema()
        {
            ToolDefinition build = ToolSets.Overseer.Find("build")!;
            Assert.False(System.Array.Find(build.Parameters, parameter => parameter.Name == "rotation")!.Required);
            Assert.False(System.Array.Find(build.Parameters, parameter => parameter.Name == "material")!.Required);
        }
    }
}
