using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record MarkTarget(string Label, int CellX, int CellZ, bool IsTree, bool ReadyNow, bool AlreadyMarked);

    public sealed record NearbyAnimal(string Label, int CellX, int CellZ);

    public static class MarkRules
    {
        public const int HuntSearchCells = 10;

        public static string? Refusal(WorkToMark work, MarkTarget target)
        {
            string what = "the " + target.Label + " at " + Cell(target.CellX, target.CellZ);
            if (work == WorkToMark.Chop && !target.IsTree)
                return what + " is not a tree";
            if (work == WorkToMark.Chop && !target.ReadyNow)
                return what + " is too young to give wood";
            if (work == WorkToMark.Harvest && target.IsTree)
                return what + " is a tree: use chop";
            if (work == WorkToMark.Harvest && !target.ReadyNow)
                return what + " has nothing to harvest now";
            if (target.AlreadyMarked)
                return what + " is already marked to " + Word(work);
            return null;
        }

        public static string Marked(WorkToMark work, MarkTarget target)
        {
            return "marked the " + target.Label + " at " + Cell(target.CellX, target.CellZ) + " to " + Word(work) + " as " + WorkTypeName(work) + " work";
        }

        public static string Word(WorkToMark work)
        {
            switch (work)
            {
                case WorkToMark.Chop: return "chop";
                case WorkToMark.Harvest: return "harvest";
                case WorkToMark.Hunt: return "hunt";
                default: return "mine";
            }
        }

        public static bool TryReadWork(string word, out WorkToMark work)
        {
            switch (word.Trim().ToLowerInvariant())
            {
                case "chop": work = WorkToMark.Chop; return true;
                case "harvest": work = WorkToMark.Harvest; return true;
                case "hunt": work = WorkToMark.Hunt; return true;
                case "mine": work = WorkToMark.Mine; return true;
                default: work = WorkToMark.Chop; return false;
            }
        }

        public static NearbyAnimal? PickAnimal(string asked, IReadOnlyList<NearbyAnimal> nearestFirst)
        {
            return nearestFirst.FirstOrDefault(animal => NameMatching.Same(asked, animal.Label));
        }

        public static string NoSuchAnimalNear(string asked, int x, int z, IReadOnlyList<NearbyAnimal> nearestFirst)
        {
            if (nearestFirst.Count == 0)
                return NothingThere(WorkToMark.Hunt, x, z);
            return "there is no " + asked + " within " + HuntSearchCells + " cells of " + Cell(x, z) + ". Animals there: "
                + string.Join(", ", nearestFirst.Select(animal => animal.Label + " at " + Cell(animal.CellX, animal.CellZ)));
        }

        public static string NothingThere(WorkToMark work, int x, int z)
        {
            string cell = Cell(x, z);
            switch (work)
            {
                case WorkToMark.Chop: return "there is no tree at " + cell;
                case WorkToMark.Harvest: return "there is no plant at " + cell;
                case WorkToMark.Hunt: return "there is no wild animal within " + HuntSearchCells + " cells of " + cell + ". Animals move. Take a cell from Nearest wild animals and try again";
                default: return "there is no rock to mine at " + cell;
            }
        }

        private static string WorkTypeName(WorkToMark work)
        {
            switch (work)
            {
                case WorkToMark.Hunt: return "Hunting";
                case WorkToMark.Mine: return "Mining";
                default: return "Plant cutting";
            }
        }

        private static string Cell(int x, int z)
        {
            return "(" + x + "," + z + ")";
        }
    }
}
