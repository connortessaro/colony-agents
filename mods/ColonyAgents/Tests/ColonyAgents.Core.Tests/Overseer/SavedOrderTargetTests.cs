using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class SavedOrderTargetTests
    {
        private static readonly OrderTarget[] OneOfEachKind =
        {
            new BlueprintsTarget(new[] { new PlacedBlueprint("Wall", false, 3, 4), new PlacedBlueprint("WoodPlankFloor", true, 5, 6) }),
            new BillTarget("Bill_12"),
            new StockpileTarget(7),
            new ResearchTarget("Electricity"),
        };

        [Fact]
        public void EveryKindOfTargetHasAnExampleHere()
        {
            IEnumerable<Type> kinds = typeof(OrderTarget).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(OrderTarget)) && !type.IsAbstract);
            Assert.Equal(kinds.OrderBy(type => type.Name), OneOfEachKind.Select(target => target.GetType()).OrderBy(type => type.Name));
        }

        [Fact]
        public void EveryKindOfTargetReadsBackAsTheSameTarget()
        {
            foreach (OrderTarget target in OneOfEachKind)
            {
                SavedOrderTarget? saved = SavedOrderTarget.From(target);
                Assert.NotNull(saved);
                AssertSameTarget(target, saved!.ToTarget());
            }
        }

        [Fact]
        public void ATargetSavedByEarlierVersionsReadsBackWithTheSameValues()
        {
            AssertSameTarget(new BillTarget("Bill_12"), new SavedOrderTarget("bill", "Bill_12", null).ToTarget());
            AssertSameTarget(new StockpileTarget(7), new SavedOrderTarget("stockpile", "7", null).ToTarget());
            AssertSameTarget(new ResearchTarget("Electricity"), new SavedOrderTarget("research", "Electricity", null).ToTarget());
            AssertSameTarget(
                new BlueprintsTarget(new[] { new PlacedBlueprint("Wall", false, 3, 4), new PlacedBlueprint("WoodPlankFloor", true, 5, 6) }),
                new SavedOrderTarget("blueprints", "", new[] { "Wall|thing|3|4", "WoodPlankFloor|floor|5|6" }).ToTarget());
        }

        [Fact]
        public void ATargetIsSavedInTheFormEarlierVersionsRead()
        {
            Assert.Equal(new SavedOrderTarget("stockpile", "7", null), SavedOrderTarget.From(new StockpileTarget(7)));
            SavedOrderTarget? blueprints = SavedOrderTarget.From(new BlueprintsTarget(new[] { new PlacedBlueprint("WoodPlankFloor", true, 5, 6) }));
            Assert.Equal("blueprints", blueprints!.Kind);
            Assert.Equal(new[] { "WoodPlankFloor|floor|5|6" }, blueprints.Blueprints);
        }

        [Fact]
        public void AnUnknownKindOrABadStockpileNumberReadsAsNoTarget()
        {
            Assert.Null(new SavedOrderTarget("", "", null).ToTarget());
            Assert.Null(new SavedOrderTarget("trench", "3", null).ToTarget());
            Assert.Null(new SavedOrderTarget("stockpile", "seven", null).ToTarget());
        }

        [Fact]
        public void ABrokenBlueprintEntryIsSkipped()
        {
            OrderTarget? target = new SavedOrderTarget("blueprints", "", new[] { "Wall|thing|3|4", "Wall|thing|x|4", "Wall" }).ToTarget();
            Assert.Equal(new[] { new PlacedBlueprint("Wall", false, 3, 4) }, Assert.IsType<BlueprintsTarget>(target).Placed);
        }

        private static void AssertSameTarget(OrderTarget expected, OrderTarget? actual)
        {
            if (expected is BlueprintsTarget expectedBlueprints)
                Assert.Equal(expectedBlueprints.Placed, Assert.IsType<BlueprintsTarget>(actual).Placed);
            else
                Assert.Equal(expected, actual);
        }
    }
}
