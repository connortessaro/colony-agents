using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public sealed class TileSeen
    {
        public int Tile;
        public string Biome = "";
        public string Hilliness = "";
        public double Temperature;
        public double MinTemperature;
        public double MaxTemperature;
        public double Rainfall;
        public double AnimalDensity;
        public double Swampiness;
        public bool Coastal;
        public int Rivers;
        public bool WaterCovered;
        public double Distance;
    }

    public static class WorldTileRules
    {
        private static readonly IReadOnlyDictionary<string, double> BiomeScore = new Dictionary<string, double>
        {
            ["temperate forest"] = 40,
            ["boreal forest"] = 30,
            ["tundra"] = 12,
            ["cold bog"] = 10,
            ["temperate swamp"] = 10,
            ["arid shrubland"] = 4,
            ["desert"] = 0,
            ["extreme desert"] = -20,
            ["ice sheet"] = -40,
            ["sea ice"] = -60,
            ["tropical rainforest"] = 8,
            ["tropical desert"] = 2,
            ["arctic"] = -10,
        };

        public static double Score(TileSeen tile)
        {
            string biome = tile.Biome.ToLowerInvariant();
            double score = BiomeScore.TryGetValue(biome, out double known) ? known : 5;
            score += tile.AnimalDensity * 10;
            score += System.Math.Min(tile.Rainfall / 100.0, 6);
            if (tile.MinTemperature > -18)
            {
                score += 6;
            }
            if (tile.Hilliness.ToLowerInvariant() is "flat" or "small hills")
            {
                score += 4;
            }
            if (tile.Coastal)
            {
                score += 3;
            }
            score -= tile.Swampiness * 4;
            return score;
        }

        public static IEnumerable<TileSeen> Rank(IEnumerable<TileSeen> tiles, string? biomeWanted, int limit)
        {
            IEnumerable<TileSeen> usable = tiles.Where(tile => !tile.WaterCovered);
            if (!string.IsNullOrWhiteSpace(biomeWanted))
            {
                usable = usable.Where(tile => PawnNames.SameText(tile.Biome, biomeWanted.Trim()));
            }
            return usable.OrderByDescending(Score).Take(limit);
        }

        public static Json Summary(IEnumerable<TileSeen> tiles, string? biomeWanted, int limit, bool byDistance = false)
        {
            if (string.IsNullOrWhiteSpace(biomeWanted))
            {
                List<Json> biomes = tiles
                    .Where(tile => !tile.WaterCovered)
                    .GroupBy(tile => tile.Biome)
                    .Select(group => Json.Object(
                        ("biome", Json.Text(group.Key)),
                        ("tiles", Json.Number(group.Count())),
                        ("avgMinTemp", Json.Number(System.Math.Round(group.Average(tile => tile.MinTemperature), 1))),
                        ("avgMaxTemp", Json.Number(System.Math.Round(group.Average(tile => tile.MaxTemperature), 1))),
                        ("bestTile", Json.Number(Rank(group, null, 1).FirstOrDefault()?.Tile ?? -1))))
                    .OrderByDescending(entry => entry.NumberOrNull("tiles") ?? 0)
                    .ToList();
                return Json.Object(("biomes", Json.List(biomes)));
            }
            IEnumerable<TileSeen> usable = tiles.Where(tile => !tile.WaterCovered && PawnNames.SameText(tile.Biome, biomeWanted.Trim()));
            List<TileSeen> ranked = (byDistance
                ? usable.OrderBy(tile => tile.Distance).Take(limit)
                : Rank(usable, biomeWanted, limit)).ToList();
            return Json.Object(
                ("biomeWanted", Json.Text(biomeWanted)),
                ("returned", Json.Number(ranked.Count)),
                ("tiles", Json.List(ranked.Select(One))));
        }

        public static Json NeighborsReply(int homeTile, TileSeen home, IEnumerable<TileSeen> neighbors)
        {
            return Json.Object(
                ("homeTile", Json.Number(homeTile)),
                ("homeBiome", Json.Text(home.Biome)),
                ("neighbors", Json.List(neighbors.Select(One))));
        }

        public static Json SelectReply(TileSeen tile, bool canDoNext)
        {
            return Json.Object(
                ("changed", Json.Bool(true)),
                ("tile", Json.Number(tile.Tile)),
                ("biome", Json.Text(tile.Biome)),
                ("hilliness", Json.Text(tile.Hilliness)),
                ("minTemp", Json.Number(System.Math.Round(tile.MinTemperature, 1))),
                ("maxTemp", Json.Number(System.Math.Round(tile.MaxTemperature, 1))),
                ("rainfall", Json.Number(System.Math.Round(tile.Rainfall))),
                ("animalDensity", Json.Number(System.Math.Round(tile.AnimalDensity, 2))),
                ("coastal", Json.Bool(tile.Coastal)),
                ("rivers", Json.Number(tile.Rivers)),
                ("canDoNext", Json.Bool(canDoNext)),
                ("message", Json.Text("Selected tile " + tile.Tile + " (" + tile.Biome + ")." + (canDoNext ? "" : " The landing page still refuses Next."))));
        }

        public static Json NextReply()
        {
            return Json.Object(
                ("changed", Json.Bool(true)),
                ("message", Json.Text("Pressed Next on the landing-site page; the game is on the next page.")));
        }

        public static Refusal NoWorld()
        {
            return new Refusal(
                RefusalCode.NoGame,
                "No world is generated yet.",
                "Open New Colony and press Generate on the world page first.");
        }

        public static Refusal UnknownTile(int tile)
        {
            return new Refusal(
                RefusalCode.NotInList,
                "No tile " + tile + " on this planet.",
                "Call the list first and use a tile id it returned.");
        }

        private static Json One(TileSeen tile)
        {
            return Json.Object(
                ("tile", Json.Number(tile.Tile)),
                ("biome", Json.Text(tile.Biome)),
                ("hilliness", Json.Text(tile.Hilliness)),
                ("avgTemp", Json.Number(System.Math.Round(tile.Temperature, 1))),
                ("minTemp", Json.Number(System.Math.Round(tile.MinTemperature, 1))),
                ("maxTemp", Json.Number(System.Math.Round(tile.MaxTemperature, 1))),
                ("rainfall", Json.Number(System.Math.Round(tile.Rainfall))),
                ("animalDensity", Json.Number(System.Math.Round(tile.AnimalDensity, 2))),
                ("swampiness", Json.Number(System.Math.Round(tile.Swampiness, 2))),
                ("coastal", Json.Bool(tile.Coastal)),
                ("rivers", Json.Number(tile.Rivers)),
                ("distance", Json.Number(System.Math.Round(tile.Distance, 2))),
                ("score", Json.Number(System.Math.Round(Score(tile), 1))));
        }
    }
}
