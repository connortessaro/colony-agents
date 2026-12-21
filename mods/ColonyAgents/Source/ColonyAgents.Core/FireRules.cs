using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record FireCell(int X, int Z);

    public sealed record FireStart(FireCell Cell, int FiresAround)
    {
        public bool Reachable { get; init; } = true;
        public string? OutsideYourAllowedArea { get; init; }
    }

    public abstract record FireSearch(int AskedX, int AskedZ);

    public sealed record FireFound(int AskedX, int AskedZ, FireStart Start) : FireSearch(AskedX, AskedZ);

    public sealed record NoFireNear(int AskedX, int AskedZ, FireCell? NearestOnMap) : FireSearch(AskedX, AskedZ);

    public sealed record FirefighterFacts
    {
        public bool CanManipulate { get; init; } = true;
        public bool FirefightingDisabled { get; init; }
    }

    public static class FireRules
    {
        public const int SearchCells = 4;
        public const int MostCellsListed = 5;
        public const int CellsFromAColonyBuildingThatCount = 2;

        public static string NearestFirst(int fromX, int fromZ, IEnumerable<FireCell> fires)
        {
            List<int> distances = fires.Select(fire => ColonyText.CellsAway(fromX, fromZ, fire.X, fire.Z)).ToList();
            List<FireCell> nearestFirst = fires.OrderBy(fire => ColonyText.CellsAway(fromX, fromZ, fire.X, fire.Z)).ToList();
            string cells = string.Join(", ", nearestFirst.Take(MostCellsListed).Select(fire => Cell(fire.X, fire.Z)));
            int unlisted = nearestFirst.Count - MostCellsListed;
            string more = unlisted > 0 ? " and " + unlisted + " more burning " + (unlisted == 1 ? "cell" : "cells") : "";
            int nearest = distances.Min();
            int farthest = distances.Max();
            return cells + more + ", " + (nearest == farthest ? ColonyText.AwayText(nearest) : nearest + " to " + ColonyText.AwayText(farthest));
        }

        public static string SinceILastLooked(int burningWhenILastLooked, int burningNow)
        {
            if (burningNow < 1)
                throw new ArgumentOutOfRangeException(nameof(burningNow), burningNow, "a fire line needs a burning cell");
            if (burningWhenILastLooked < 1)
                return "";
            string change = burningNow > burningWhenILastLooked ? "grew from " + burningWhenILastLooked + " to " + burningNow
                : burningNow < burningWhenILastLooked ? "shrank from " + burningWhenILastLooked + " to " + burningNow
                : "held at " + burningNow;
            return "; it " + change + " burning " + (burningNow == 1 ? "cell" : "cells") + " since I last looked";
        }

        public static string? Refusal(FireSearch search, FirefighterFacts you)
        {
            if (you.FirefightingDisabled)
                return "you are incapable of firefighting";
            if (!you.CanManipulate)
                return "you cannot beat out fires: your hands are too hurt";
            switch (search)
            {
                case NoFireNear none:
                    return "no fire burns within " + SearchCells + " cells of " + Cell(none.AskedX, none.AskedZ)
                        + (none.NearestOnMap is FireCell nearest ? "; the nearest fire burns at " + Cell(nearest.X, nearest.Z) : "; no fire burns on your map");
                case FireFound found when !found.Start.Reachable:
                    return "you cannot reach the fire at " + Cell(found.Start.Cell.X, found.Start.Cell.Z);
                case FireFound found when found.Start.OutsideYourAllowedArea is string area:
                    return "the fire at " + Cell(found.Start.Cell.X, found.Start.Cell.Z) + " lies outside your allowed area, " + area;
                case FireFound:
                    return null;
                default:
                    throw new ArgumentOutOfRangeException(nameof(search), search, "unknown fire search");
            }
        }

        public static string Fighting(FireStart start)
        {
            string first = "beating out the fire at " + Cell(start.Cell.X, start.Cell.Z);
            int others = start.FiresAround - 1;
            return others > 0 ? first + ", then the " + others + " other " + (others == 1 ? "fire" : "fires") + " near it, nearest first" : first;
        }

        private static string Cell(int x, int z)
        {
            return "(" + x + "," + z + ")";
        }
    }
}
