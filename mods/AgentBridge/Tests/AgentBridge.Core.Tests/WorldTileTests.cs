using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using Xunit;

public class WorldTileTests
{
    private static TileSeen Tile(int id, string biome, double minTemp = 5, double animals = 1) => new TileSeen
    {
        Tile = id,
        Biome = biome,
        Hilliness = "Small hills",
        MinTemperature = minTemp,
        MaxTemperature = minTemp + 25,
        Rainfall = 600,
        AnimalDensity = animals,
        Coastal = true,
    };

    private static readonly TileSeen Sea = new TileSeen { Tile = 99, Biome = "Ocean", WaterCovered = true };

    [Fact]
    public void TemperateForestScoresAboveDesert()
    {
        TileSeen forest = Tile(1, "temperate forest");
        TileSeen desert = Tile(2, "desert");

        Assert.True(WorldTileRules.Score(forest) > WorldTileRules.Score(desert));
    }

    [Fact]
    public void DenseWildlifeAndWarmWintersScoreHigher()
    {
        TileSeen rich = Tile(1, "temperate forest", minTemp: 0, animals: 1.5);
        TileSeen poor = Tile(2, "temperate forest", minTemp: -25, animals: 0.2);

        Assert.True(WorldTileRules.Score(rich) > WorldTileRules.Score(poor));
    }

    [Fact]
    public void RankDropsWaterAndOtherBiomesAndHonorsTheLimit()
    {
        List<TileSeen> tiles = new List<TileSeen>
        {
            Sea,
            Tile(1, "temperate forest"),
            Tile(2, "temperate forest", minTemp: -30),
            Tile(3, "desert"),
        };

        List<TileSeen> ranked = WorldTileRules.Rank(tiles, "temperate forest", 1).ToList();

        Assert.Single(ranked);
        Assert.Equal(1, ranked[0].Tile);
    }

    [Fact]
    public void AMissingBiomeMatchesNothing()
    {
        List<TileSeen> tiles = new List<TileSeen> { Tile(1, "temperate forest") };

        Assert.Empty(WorldTileRules.Rank(tiles, "tundra", 15));
    }

    [Fact]
    public void TheSummaryWithoutABiomeNamesEveryBiomeWithABestTile()
    {
        List<TileSeen> tiles = new List<TileSeen> { Tile(1, "temperate forest"), Tile(2, "desert"), Tile(3, "desert"), Sea };

        Json reply = WorldTileRules.Summary(tiles, null, 15);

        Json biomes = reply.Get("biomes")!;
        Assert.Equal(2, biomes.Items!.Count);
        Assert.Equal("desert", biomes.Items[0].TextOrNull("biome"));
        Assert.NotNull(biomes.Items[0].Get("bestTile"));
    }

    [Fact]
    public void TheSummaryWithABiomeRanksTiles()
    {
        List<TileSeen> tiles = new List<TileSeen> { Tile(1, "temperate forest"), Tile(2, "temperate forest", minTemp: -30), Sea };

        Json reply = WorldTileRules.Summary(tiles, "temperate forest", 15);

        Assert.Equal("temperate forest", reply.TextOrNull("biomeWanted"));
        Assert.Equal(2, reply.Get("tiles")!.Items!.Count);
        Assert.Equal(1, reply.Get("tiles")!.Items[0].NumberOrNull("tile"));
    }

    [Fact]
    public void TheSelectReplyCarriesTheTileFacts()
    {
        TileSeen tile = Tile(7, "boreal forest", minTemp: -12);

        Json reply = WorldTileRules.SelectReply(tile, canDoNext: true);

        Assert.True(reply.Get("changed")!.AsBool);
        Assert.Equal(7, reply.NumberOrNull("tile"));
        Assert.Equal("boreal forest", reply.TextOrNull("biome"));
        Assert.True(reply.Get("canDoNext")!.AsBool);
    }

    [Fact]
    public void TheNextReplyAnnouncesThePageChange()
    {
        Json reply = WorldTileRules.NextReply();

        Assert.True(reply.Get("changed")!.AsBool);
        Assert.Contains("next page", reply.TextOrNull("message"));
    }

    [Fact]
    public void NoWorldIsANoGameRefusal()
    {
        Assert.Equal(RefusalCode.NoGame, WorldTileRules.NoWorld().Code);
        Assert.Equal(RefusalCode.NotInList, WorldTileRules.UnknownTile(5).Code);
    }
}

public class CaravanTests
{
    private static CaravanSeen Caravan(int tile) => new CaravanSeen
    {
        Id = 3,
        Tile = tile,
        Pawns = new List<string> { "Mena" },
        FoodDays = 0.4,
    };

    [Fact]
    public void StatusNamesTheTilePawnsAndFood()
    {
        CaravanSeen caravan = Caravan(777);

        Json reply = CaravanRules.StatusReply(caravan);

        Assert.Equal(777, reply.NumberOrNull("tile"));
        Assert.Null(reply.TextOrNull("destinationTile"));
        Assert.Contains("Mena", reply.Get("pawns")!.Items!.Select(item => item.AsText));
        Assert.True(reply.NumberOrNull("foodDays") < 1);
    }

    [Fact]
    public void AFormedCaravanNamesTheDestinationWhenMoving()
    {
        Json reply = CaravanRules.FormedReply(Caravan(777), moved: true, 908);

        Assert.True(reply.Get("changed")!.AsBool);
        Assert.Equal("908", reply.TextOrNull("destinationTile"));
        Assert.Contains("walking to tile 908", reply.TextOrNull("message"));
    }

    [Fact]
    public void FormingWithoutAMoveNamesTheHomeTile()
    {
        Json reply = CaravanRules.FormedReply(Caravan(777), moved: false, null);

        Assert.Null(reply.TextOrNull("destinationTile"));
        Assert.Equal(777, reply.NumberOrNull("tile"));
        Assert.Contains("formed on tile 777", reply.TextOrNull("message"));
    }

    [Fact]
    public void AMoveReplyNamesTheDestination()
    {
        Json reply = CaravanRules.MoveReply(Caravan(777), 908);

        Assert.True(reply.Get("changed")!.AsBool);
        Assert.Equal(908, reply.NumberOrNull("destinationTile"));
    }

    [Fact]
    public void MissingPiecesRefuseCleanly()
    {
        Assert.Equal(RefusalCode.NotNow, CaravanRules.NoCaravan().Code);
        Assert.Equal(RefusalCode.NotNow, CaravanRules.NoColonists().Code);
        Assert.Equal(RefusalCode.NotInList, CaravanRules.UnknownDestination(5).Code);
    }
}

public class WorldUiTests
{
    [Fact]
    public void TheDesignateReplyCarriesCountsAndRejections()
    {
        Json reply = WorldUiRules.DesignateReply("hunt", 3, 3, new[] { "(5, 5): blocked" });

        Assert.True(reply.Get("changed")!.AsBool);
        Assert.Equal("hunt", reply.TextOrNull("designator"));
        Assert.Equal(3, reply.NumberOrNull("acceptedCells"));
        Assert.Contains("(5, 5): blocked", reply.Get("rejectedCells")!.Items!.Select(item => item.AsText));
    }

    [Fact]
    public void TheAlertsAndLettersRepliesShapeTheRows()
    {
        Json alerts = WorldUiRules.AlertsReply(new[] { ("starvation", "high", (string?)"Mena is starving.") });
        Assert.Equal("starvation", alerts.Get("alerts")!.Items![0].TextOrNull("label"));

        Json letters = WorldUiRules.LettersReply(new[] { (0, "raid", "RaidBE", false) });
        Assert.Equal("raid", letters.Get("letters")!.Items![0].TextOrNull("label"));
        Assert.False(letters.Get("letters")!.Items![0].Get("dismissible")!.AsBool);
    }
}
