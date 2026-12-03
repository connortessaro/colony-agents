using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgentBridge.Core;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace AgentBridge.Game
{
    public static class WorldTileTools
    {
        public static ToolResult WorldTile(Json arguments)
        {
            World? world = Find.World;
            if (world == null)
            {
                return ToolResult.Refused(WorldTileRules.NoWorld());
            }
            WorldGrid grid = Find.WorldGrid;
            int? select = (int?)arguments.NumberOrNull("select");
            int? neighborsOf = (int?)arguments.NumberOrNull("neighborsOf");
            int? nearTile = (int?)arguments.NumberOrNull("nearTile");
            bool next = arguments.Get("next")?.AsBool ?? false;
            string? biomeWanted = arguments.TextOrNull("biome");
            int limit = (int)(arguments.NumberOrNull("limit") ?? 15);

            if (neighborsOf != null)
            {
                return Neighbors(grid, neighborsOf.Value);
            }
            if (select != null)
            {
                return SelectTile(grid, select.Value);
            }
            if (next)
            {
                return NextPage();
            }
            List<TileSeen> tiles = ReadTiles(grid, nearTile);
            if (nearTile != null && biomeWanted != null)
            {
                return ToolResult.Done(WorldTileRules.Summary(tiles, biomeWanted, limit, byDistance: true));
            }
            return ToolResult.Done(WorldTileRules.Summary(tiles, biomeWanted, limit));
        }

        private static List<TileSeen> ReadTiles(WorldGrid grid, int? nearTile)
        {
            UnityEngine.Vector3? homeCenter = nearTile == null ? null : grid.GetTileCenter(grid[nearTile.Value].tile);
            List<TileSeen> tiles = new List<TileSeen>();
            foreach (object tileObject in grid.Tiles)
            {
                if (tileObject is Tile tile)
                {
                    TileSeen seen = ReadTile(tile);
                    if (homeCenter != null)
                    {
                        seen.Distance = UnityEngine.Vector3.Distance(homeCenter.Value, grid.GetTileCenter(tile.tile));
                    }
                    tiles.Add(seen);
                }
            }
            return tiles;
        }

        private static TileSeen ReadTile(Tile tile)
        {
            var asSurface = (SurfaceTile)tile;
            return new TileSeen
            {
                Tile = tile.tile.tileId,
                Biome = tile.PrimaryBiome.label,
                Hilliness = tile.hilliness.ToString(),
                Temperature = tile.temperature,
                MinTemperature = tile.MinTemperature,
                MaxTemperature = tile.MaxTemperature,
                Rainfall = tile.rainfall,
                AnimalDensity = tile.AnimalDensity,
                Swampiness = tile.swampiness,
                Coastal = tile.IsCoastal,
                Rivers = asSurface.Rivers?.Count ?? 0,
                WaterCovered = tile.WaterCovered,
            };
        }

        private static ToolResult Neighbors(WorldGrid grid, int tileId)
        {
            if (tileId < 0 || tileId >= grid.TilesCount)
            {
                return ToolResult.Refused(WorldTileRules.UnknownTile(tileId));
            }
            Tile home = grid[tileId];
            List<PlanetTile> neighbors = new List<PlanetTile>();
            grid.GetTileNeighbors(home.tile, neighbors);
            List<TileSeen> facts = neighbors
                .Select(neighbor => (Tile)grid[neighbor])
                .Select(ReadTile)
                .OrderByDescending(WorldTileRules.Score)
                .ToList();
            return ToolResult.Done(WorldTileRules.NeighborsReply(tileId, ReadTile(home), facts));
        }

        private static ToolResult SelectTile(WorldGrid grid, int tileId)
        {
            if (tileId < 0 || tileId >= grid.TilesCount)
            {
                return ToolResult.Refused(WorldTileRules.UnknownTile(tileId));
            }
            Tile tile = grid[tileId];
            WorldSelector selector = Find.WorldSelector;
            PlanetTile planetTile = tile.tile;
            selector.SelectFirstOrNextAt(planetTile);
            PlanetTile selected = selector.SelectedTile;
            if (selected.tileId != tileId)
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.RefusedByGame,
                    "The world selector did not take tile " + tileId + "; it holds tile " + selected.tileId + ".",
                    "Try the select call again.",
                    nothingChanged: selected.tileId == 0 && tileId != 0));
            }
            bool canDoNext = CanDoNext();
            return ToolResult.Done(WorldTileRules.SelectReply(ReadTile(tile), canDoNext));
        }

        private static ToolResult NextPage()
        {
            Page_SelectStartingSite? page = Find.WindowStack.Windows.OfType<Page_SelectStartingSite>().FirstOrDefault();
            if (page == null)
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.NotNow,
                    "The landing-site page is not open.",
                    "Open New Colony and reach the landing-site page first."));
            }
            if (!(bool)PageMethod("CanDoNext").Invoke(page, null)!)
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.NotNow,
                    "The landing page refuses Next: no livable tile is selected.",
                    "Call the list, select a tile, then press Next again."));
            }
            PageMethod("DoNext").Invoke(page, null);
            return ToolResult.Done(WorldTileRules.NextReply());
        }

        private static bool CanDoNext()
        {
            Page_SelectStartingSite? page = Find.WindowStack.Windows.OfType<Page_SelectStartingSite>().FirstOrDefault();
            return page != null && (bool)PageMethod("CanDoNext").Invoke(page, null)!;
        }

        private static MethodInfo PageMethod(string name)
        {
            return typeof(Page_SelectStartingSite).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("Page_SelectStartingSite." + name + " is missing; the self-check should have caught it.");
        }
    }
}
