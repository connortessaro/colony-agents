using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PlaceHeaterTests
    {
        private static readonly HeatFacts IndoorsBeforeElectricity = new HeatFacts(118, 131, OpenToTheOutside: false, ElectricityResearched: false, PoweredConduitNear: false, HeaterSkillNeeded: 5, BestConstructionSkill: 8, CampfireWoodPerDay: 10, HeaterMaterialsShort: new MaterialCount[0]);

        [Fact]
        public void ACellMakesAColonyProjectThatStartsNoJob()
        {
            Assert.True(ToolCallAction.TryMake(new ToolCall("place_heater", "{\"x\":118,\"z\":131}"), ToolSets.Pawn, out ColonistAction? action, out string error), error);

            Assert.Equal(new PlaceHeater(118, 131), action);
            Assert.IsAssignableFrom<ColonyProject>(action);
            Assert.False(action!.StartsJob);
        }

        [Fact]
        public void TheCellNeedsWholeNumbers()
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("place_heater", "{\"x\":118}"), ToolSets.Pawn, out _, out string error));

            Assert.Contains("x and z", error);
        }

        [Fact]
        public void TheLineParsesBackToTheSameAction()
        {
            var place = new PlaceHeater(7, 249);

            Assert.True(ActionText.TryParse(place.Line, out ColonistAction? parsed, out string error), error);
            Assert.Equal(place, parsed);
        }

        [Fact]
        public void ACellOpenToTheOutsideIsRefusedNamingTheCellAndThatHeatEscapes()
        {
            string? refusal = HeatRules.Refusal(IndoorsBeforeElectricity with { OpenToTheOutside = true });

            Assert.NotNull(refusal);
            Assert.Contains("(118,131)", refusal);
            Assert.Contains("escapes", refusal);
            Assert.Null(HeatRules.Refusal(IndoorsBeforeElectricity));
        }

        [Theory]
        [InlineData(false, false, 8, HeatSource.Campfire)]
        [InlineData(false, true, 8, HeatSource.Campfire)]
        [InlineData(true, false, 8, HeatSource.Campfire)]
        [InlineData(true, true, 4, HeatSource.Campfire)]
        [InlineData(true, true, 5, HeatSource.Heater)]
        public void AnElectricHeaterNeedsTheResearchAPoweredConduitAndABuilderSkilledEnough(bool researched, bool powered, int bestConstructionSkill, HeatSource expected)
        {
            Assert.Equal(expected, HeatRules.Source(IndoorsBeforeElectricity with { ElectricityResearched = researched, PoweredConduitNear = powered, BestConstructionSkill = bestConstructionSkill }));
        }

        [Fact]
        public void AHeaterTheMapHasTooFewMaterialsForBecomesACampfireThatNamesWhatIsShort()
        {
            HeatFacts poweredButShort = IndoorsBeforeElectricity with
            {
                ElectricityResearched = true,
                PoweredConduitNear = true,
                HeaterMaterialsShort = new[] { new MaterialCount("steel", 50, 20) },
            };

            Assert.Equal(HeatSource.Campfire, HeatRules.Source(poweredButShort));
            string note = HeatRules.Note(poweredButShort);
            Assert.Contains("50 steel", note);
            Assert.Contains("20 steel", note);
            Assert.Contains("10 wood a day", note);
        }

        [Fact]
        public void ACampfireSaysWhyItIsNotAHeaterAndHowMuchWoodItBurns()
        {
            string beforeElectricity = HeatRules.Note(IndoorsBeforeElectricity);
            string withoutPower = HeatRules.Note(IndoorsBeforeElectricity with { ElectricityResearched = true });

            Assert.Contains("electricity", beforeElectricity);
            Assert.Contains("10 wood a day", beforeElectricity);
            Assert.Contains("conduit", withoutPower);
            Assert.Contains("(118,131)", withoutPower);
            Assert.Contains("10 wood a day", withoutPower);
        }

        [Fact]
        public void ACampfireForWantOfASkilledBuilderNamesTheSkillNeededAndTheBestThereIs()
        {
            string note = HeatRules.Note(IndoorsBeforeElectricity with { ElectricityResearched = true, PoweredConduitNear = true, BestConstructionSkill = 3 });

            Assert.Contains("Construction skill 5", note);
            Assert.Contains("3", note);
            Assert.Contains("10 wood a day", note);
        }
    }
}
