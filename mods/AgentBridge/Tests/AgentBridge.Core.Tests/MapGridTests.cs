using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using Xunit;

public class MapGridTests
{
    private static Refusal? CheckTool(string tool, string arguments)
    {
        ToolSpec spec = Tools.Named(tool)!;
        return ArgumentChecker.Check(spec.Name, spec.Arguments, JsonReader.Parse(arguments));
    }

    [Fact]
    public void AWallIsAHash()
    {
        Assert.Equal('#', CellClassifier.Symbol(new CellSeen { ImpassableBuilding = true, Building = true }));
    }

    [Fact]
    public void NaturalRockIsAPercentSign()
    {
        Assert.Equal('%', CellClassifier.Symbol(new CellSeen { ImpassableBuilding = true, NaturalRock = true, Building = true }));
    }

    [Fact]
    public void FogHidesWhateverIsUnderIt()
    {
        Assert.Equal(' ', CellClassifier.Symbol(new CellSeen { Fogged = true, Fire = true, Door = true, Building = true }));
    }

    [Fact]
    public void FireShowsOverADoor()
    {
        Assert.Equal('!', CellClassifier.Symbol(new CellSeen { Fire = true, Door = true, Building = true }));
    }

    [Fact]
    public void ADoorIsAPlusEvenWithATrapOnIt()
    {
        Assert.Equal('+', CellClassifier.Symbol(new CellSeen { Door = true, Building = true, Trap = true }));
    }

    [Fact]
    public void ATrapOnOpenGroundIsAnX()
    {
        Assert.Equal('x', CellClassifier.Symbol(new CellSeen { Trap = true, Building = true }));
    }

    [Fact]
    public void SlowGroundStartsAtCostTen()
    {
        Assert.Equal(',', CellClassifier.Symbol(new CellSeen { PathCost = 10 }));
        Assert.Equal('.', CellClassifier.Symbol(new CellSeen { PathCost = 9 }));
    }

    [Fact]
    public void ImpassableTerrainIsATilde()
    {
        Assert.Equal('~', CellClassifier.Symbol(new CellSeen { ImpassableTerrain = true }));
    }

    [Fact]
    public void TheLegendNamesEverySymbolTheClassifierDraws()
    {
        Json legend = CellClassifier.Legend();
        var cells = new[]
        {
            new CellSeen { Fogged = true },
            new CellSeen { Fire = true },
            new CellSeen { Door = true },
            new CellSeen { ImpassableBuilding = true, NaturalRock = true },
            new CellSeen { ImpassableBuilding = true },
            new CellSeen { ImpassableTerrain = true },
            new CellSeen { Trap = true },
            new CellSeen { Tree = true },
            new CellSeen { Building = true },
            new CellSeen { PathCost = 20 },
            new CellSeen(),
        };

        Assert.All(cells, cell => Assert.True(legend.Has(CellClassifier.Symbol(cell).ToString())));
        Assert.Equal("wall or other impassable building", legend.TextOrNull("#"));
    }

    [Fact]
    public void RowsRunNorthFirst()
    {
        MapRect rect = MapRect.Clamp(0, 0, 2, 1, 10, 10, out _)!;

        List<string> rows = rect.RowsNorthFirst((x, z) => new CellSeen { ImpassableBuilding = x == 0 && z == 1 });

        Assert.Equal(new[] { "#..", "..." }, rows);
    }

    [Fact]
    public void ARectWithNoEdgesCoversTheWholeMap()
    {
        MapRect rect = MapRect.Clamp(null, null, null, null, 250, 200, out Refusal? refusal)!;

        Assert.Null(refusal);
        Assert.Equal((0, 0, 249, 199), (rect.MinX, rect.MinZ, rect.MaxX, rect.MaxZ));
    }

    [Fact]
    public void EdgesPastTheMapAreClamped()
    {
        MapRect rect = MapRect.Clamp(240, 0, 9999, 9999, 250, 250, out _)!;

        Assert.Equal((240, 249, 249), (rect.MinX, rect.MaxX, rect.MaxZ));
    }

    [Fact]
    public void AnEmptyRectIsRefused()
    {
        MapRect? rect = MapRect.Clamp(10, 0, 5, 5, 250, 250, out Refusal? refusal);

        Assert.Null(rect);
        Assert.Equal(RefusalCode.OutOfRange, refusal!.Code);
    }

    [Fact]
    public void APrisonerIsAPrisonerEvenWhenHostile()
    {
        Assert.Equal("prisoner", PawnKinds.Kind(new MapPawnSeen { IsPrisonerOfColony = true, HostileToPlayer = true }));
    }

    [Fact]
    public void AManhunterAnimalIsHostile()
    {
        Assert.Equal("hostile", PawnKinds.Kind(new MapPawnSeen { IsAnimal = true, HostileToPlayer = true }));
        Assert.Equal("animal", PawnKinds.Kind(new MapPawnSeen { IsAnimal = true }));
        Assert.Equal("neutral", PawnKinds.Kind(new MapPawnSeen()));
    }

    [Fact]
    public void APawnReplyCarriesItsIdKindAndRoute()
    {
        var seen = new MapGridSeen
        {
            Pawns = new List<MapPawnSeen>
            {
                new MapPawnSeen
                {
                    Id = "Human12", Name = "Wolle", HostileToPlayer = true, X = 5, Z = 6,
                    LordJob = "LordJob_AssaultColony", Destination = new Cell(9, 6),
                    Path = new List<Cell> { new Cell(6, 6), new Cell(7, 6) },
                },
            },
        };

        Json pawn = MapGridReply.ToJson(seen).Get("pawns")!.Items.Single();

        Assert.Equal("Human12", pawn.TextOrNull("id"));
        Assert.Equal("hostile", pawn.TextOrNull("kind"));
        Assert.Equal("LordJob_AssaultColony", pawn.TextOrNull("lordJob"));
        Assert.Equal(9, pawn.Get("destination")!.NumberOrNull("x"));
        Assert.Equal(7, pawn.Get("path")!.Items[1].Items[0].AsNumber);
    }

    [Fact]
    public void ADoorReplyNamesItsInsideAndOutsideCells()
    {
        var seen = new MapGridSeen
        {
            Doors = new List<MapDoor> { new MapDoor { Id = "Door1", X = 2, Z = 2, Inside = new Cell(2, 3), ForbiddenToColonists = true } },
        };

        Json door = MapGridReply.ToJson(seen).Get("doors")!.Items.Single();

        Assert.Equal(3, door.Get("inside")!.NumberOrNull("z"));
        Assert.True(door.Get("outside")!.IsNull);
        Assert.True(door.Get("forbiddenToColonists")!.AsBool);
    }

    [Fact]
    public void TrapsOnRouteAreListedInWalkingOrderAndSkipTheStart()
    {
        var route = new List<Cell> { new Cell(0, 0), new Cell(1, 0), new Cell(2, 0), new Cell(3, 0) };
        var traps = new Dictionary<(int X, int Z), string> { [(0, 0)] = "TrapAtStart", [(3, 0)] = "TrapLast", [(2, 0)] = "TrapFirst", [(9, 9)] = "TrapOffRoute" };

        List<TrapOnRoute> found = Routes.TrapsOnRoute(route, new Cell(0, 0), traps);

        Assert.Equal(new[] { "TrapFirst", "TrapLast" }, found.Select(trap => trap.Id));
        Assert.Equal(new[] { 2, 3 }, found.Select(trap => trap.Step));
    }

    [Fact]
    public void ARouteThatWasNotFoundCostsNothingAndHasNoCells()
    {
        Json reply = Routes.FindPathReply("normal", false, -1, new List<Cell>(), new List<TrapOnRoute>());

        Assert.False(reply.Get("found")!.AsBool);
        Assert.Equal(0, reply.NumberOrNull("cost"));
        Assert.Empty(reply.Get("cells")!.Items);
    }

    [Fact]
    public void FindPathRefusesAnUnknownMode()
    {
        Assert.Equal(RefusalCode.NotInList, CheckTool("find_path", "{\"fromX\":1,\"fromZ\":1,\"toX\":2,\"toZ\":2,\"mode\":\"fly\"}")!.Code);
    }

    [Fact]
    public void FindPathNeedsBothEnds()
    {
        Assert.Equal(RefusalCode.MissingArgument, CheckTool("find_path", "{\"fromX\":1,\"fromZ\":1,\"toX\":2}")!.Code);
    }

    [Fact]
    public void MapGridRefusesTheOldMapViewArguments()
    {
        Assert.Equal(RefusalCode.UnknownArgument, CheckTool("map_grid", "{\"x\":1,\"z\":1,\"radius\":8}")!.Code);
        Assert.Null(Tools.Named("map_view"));
    }
}
