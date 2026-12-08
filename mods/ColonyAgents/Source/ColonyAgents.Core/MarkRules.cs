using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record MarkTarget(string Label, int CellX, int CellZ, bool IsTree, bool ReadyNow, bool AlreadyMarked);

    public sealed record WildAnimal(string Kind, int X, int Z, bool MarkedToHunt);

    public sealed record Hunter(string Name, bool HuntingOn, bool CannotHunt, bool HasHuntingWeapon);

    public static class MarkRules
    {
        public const int HuntSearchCells = 30;
        public const int MostAnimalsToHunt = 10;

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
                default: return "mine";
            }
        }

        public static bool TryReadWork(string word, out WorkToMark work)
        {
            switch (word.Trim().ToLowerInvariant())
            {
                case "chop": work = WorkToMark.Chop; return true;
                case "harvest": work = WorkToMark.Harvest; return true;
                case "mine": work = WorkToMark.Mine; return true;
                default: work = WorkToMark.Chop; return false;
            }
        }

        public static AnimalPick PickToHunt(HuntAnimals order, IReadOnlyList<WildAnimal> nearestTheColonyFirst)
        {
            List<int> ofKind = Enumerable.Range(0, nearestTheColonyFirst.Count)
                .Where(each => AnimalRules.SameKind(order.Label, nearestTheColonyFirst[each].Kind))
                .ToList();
            if (ofKind.Count == 0)
                return new NoAnimalPicked("there is no wild " + order.Label + " on the map to hunt. Wild animals to hunt: " + KindsWithCounts(nearestTheColonyFirst));
            string kind = nearestTheColonyFirst[ofKind[0]].Kind;
            string where = "";
            if (order.Near != null)
            {
                MapCell near = order.Near;
                ofKind = ofKind.OrderBy(each => CellsApart(nearestTheColonyFirst[each], near)).ToList();
                WildAnimal nearest = nearestTheColonyFirst[ofKind[0]];
                where = " within " + HuntSearchCells + " cells of " + Cell(near.X, near.Z);
                ofKind = ofKind.Where(each => CellsApart(nearestTheColonyFirst[each], near) <= HuntSearchCells).ToList();
                if (ofKind.Count == 0)
                    return new NoAnimalPicked("there is no " + kind + where + "; the nearest " + kind + " is at " + Cell(nearest.X, nearest.Z)
                        + ". Leave out the cell to hunt the " + kind + " nearest the colony");
            }
            List<int> unmarked = ofKind.Where(each => !nearestTheColonyFirst[each].MarkedToHunt).ToList();
            if (unmarked.Count == 0)
                return new NoAnimalPicked("every " + kind + where + " is already marked to hunt");
            List<int> picked = unmarked.Take(order.Count).ToList();
            string note = picked.Count < order.Count ? "only " + picked.Count + " of the " + order.Count + " asked could be marked" : "";
            return new AnimalsPicked(picked, note);
        }

        public static string HuntMarked(IReadOnlyList<WildAnimal> marked, string note, string? whyNobodyHunts)
        {
            string done = "marked " + string.Join(", ", marked.Select(animal => animal.Kind + " at " + Cell(animal.X, animal.Z))) + " to hunt as Hunting work";
            if (note.Length > 0)
                done += "; " + note;
            if (whyNobodyHunts != null)
                done += "; but " + whyNobodyHunts;
            return done;
        }

        public static string? WhyNobodyHunts(IReadOnlyList<Hunter> colonists)
        {
            if (colonists.Any(colonist => colonist.HuntingOn && colonist.HasHuntingWeapon))
                return null;
            List<string> armed = colonists.Where(colonist => !colonist.CannotHunt && colonist.HasHuntingWeapon).Select(colonist => colonist.Name).ToList();
            string fix = armed.Count > 0
                ? "give Hunting to " + string.Join(" or ", armed) + ", who has a ranged weapon with ammo, with set_work"
                : "arm a colonist who has Hunting work with a ranged weapon and ammo";
            List<string> hunters = colonists.Where(colonist => colonist.HuntingOn).Select(colonist => colonist.Name).ToList();
            if (hunters.Count == 0)
                return "nobody has Hunting work on, so nobody will hunt; " + fix;
            return "no colonist with Hunting work (" + string.Join(", ", hunters) + ") has a ranged weapon with ammo, so nobody will hunt; " + fix;
        }

        private static string KindsWithCounts(IReadOnlyList<WildAnimal> animals)
        {
            if (animals.Count == 0)
                return "none";
            return string.Join(", ", animals.GroupBy(animal => animal.Kind).Select(kind => kind.Key + " (" + kind.Count() + ")"));
        }

        private static double CellsApart(WildAnimal animal, MapCell cell)
        {
            int dx = animal.X - cell.X;
            int dz = animal.Z - cell.Z;
            return System.Math.Sqrt(dx * dx + dz * dz);
        }

        public static string NothingThere(WorkToMark work, int x, int z)
        {
            string cell = Cell(x, z);
            switch (work)
            {
                case WorkToMark.Chop: return "there is no tree at " + cell;
                case WorkToMark.Harvest: return "there is no plant at " + cell;
                default: return "there is no rock to mine at " + cell;
            }
        }

        private static string WorkTypeName(WorkToMark work)
        {
            return work == WorkToMark.Mine ? "Mining" : "Plant cutting";
        }

        private static string Cell(int x, int z)
        {
            return "(" + x + "," + z + ")";
        }
    }
}
