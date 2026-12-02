using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using Xunit;

public class MapDrawTests
{
    private static Dictionary<string, string> BaseGrid(int width, int height)
    {
        var grid = new Dictionary<string, string>();
        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                grid[x + "," + z] = ".";
            }
        }
        return grid;
    }

    [Fact]
    public void PawnMarkWinsOverBaseMark()
    {
        var grid = BaseGrid(5, 3);
        grid["2,1"] = "^";
        var pawns = new List<MapPawnMark> { new MapPawnMark { Mark = "@", Id = "Human1", X = 2, Z = 1 } };
        var drawn = MapDraw.Draw(grid, 0, 0, 5, 3, pawns, new List<MapDoor>(), new List<MapTrap>());
        var rows = drawn.Get("rowStrings")!.Items.Select(item => item.AsText).ToArray();
        Assert.Equal("..@..", rows[1]);
    }

    [Fact]
    public void RowsCarryFirstXAndTopZ()
    {
        var grid = BaseGrid(4, 2);
        var drawn = MapDraw.Draw(grid, 0, 0, 4, 2, new List<MapPawnMark>(), new List<MapDoor>(), new List<MapTrap>());
        Assert.Equal(0, drawn.Get("firstX")!.AsNumber);
        Assert.Equal(0, drawn.Get("topZ")!.AsNumber);
        var rowStrings = drawn.Get("rowStrings")!.Items.Select(item => item.AsText).ToArray();
        Assert.Equal(2, rowStrings.Length);
        Assert.All(rowStrings, row => Assert.Equal("....", row));
    }

    [Fact]
    public void DoorsCarryInsideOutsideAndForbidden()
    {
        var doors = new List<MapDoor>
        {
            new MapDoor { Id = "Door1", X = 2, Z = 2, InsideX = 2, InsideZ = 3, OutsideX = 2, OutsideZ = 1, ForbiddenToColonists = true },
        };
        var drawn = MapDraw.Draw(BaseGrid(5, 5), 0, 0, 5, 5, new List<MapPawnMark>(), doors, new List<MapTrap>());
        var door = drawn.Get("doors")!.Items.First();
        Assert.Equal("Door1", door.Get("id")!.AsText);
        Assert.Equal(3, door.Get("inside")!.Get("z")!.AsNumber);
        Assert.Equal(1, door.Get("outside")!.Get("z")!.AsNumber);
        Assert.True(door.Get("forbiddenToColonists")!.AsBool);
    }

    [Fact]
    public void TrapsCarryOnColonistPath()
    {
        var traps = new List<MapTrap> { new MapTrap { Id = "Trap1", X = 1, Z = 1, OnColonistPath = true } };
        var drawn = MapDraw.Draw(BaseGrid(5, 5), 0, 0, 5, 5, new List<MapPawnMark>(), new List<MapDoor>(), traps);
        var trap = drawn.Get("traps")!.Items.First();
        Assert.Equal("Trap1", trap.Get("id")!.AsText);
        Assert.True(trap.Get("onColonistPath")!.AsBool);
    }

    [Fact]
    public void LegendExplainsTheMarks()
    {
        var drawn = MapDraw.Draw(BaseGrid(1, 1), 0, 0, 1, 1, new List<MapPawnMark>(), new List<MapDoor>(), new List<MapTrap>());
        var legend = drawn.Get("legend")!;
        Assert.Equal("wall", legend.Get("#")!.AsText);
        Assert.Equal("colonist", legend.Get("@")!.AsText);
    }
}
