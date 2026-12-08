using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record DefenderFacts(string Name, bool CanDoViolence, bool Downed, bool InMentalState, bool CanBeDrafted);

    public static class DefendRules
    {
        public const string NoHostiles = "no hostile is on the map, so there is nothing to defend against";

        public static string? WhyNotFighting(DefenderFacts colonist)
        {
            if (colonist.Downed)
                return "is down";
            if (colonist.InMentalState)
                return "is in a mental break";
            if (!colonist.CanDoViolence)
                return "cannot do violence";
            if (!colonist.CanBeDrafted)
                return "cannot be drafted";
            return null;
        }

        public static ActionResult Defended(int x, int z, IReadOnlyList<DefenderFacts> colonists, IReadOnlyList<Placement> placements, IReadOnlyList<string> cannotReach)
        {
            string cell = "(" + x + "," + z + ")";
            List<string> fighters = colonists.Where(colonist => WhyNotFighting(colonist) == null).Select(colonist => colonist.Name).ToList();
            List<string> leftOut = colonists.Where(colonist => WhyNotFighting(colonist) != null).Select(colonist => colonist.Name + " " + WhyNotFighting(colonist)).ToList();
            if (fighters.Count == 0)
                return new Refused("no colonist can fight: " + string.Join("; ", leftOut));
            string description = "drafted " + Names(fighters) + " to fight together at " + cell;
            if (placements.Count > 0)
                description += ". Where they stand: " + string.Join("; ", placements.Select(placement => MoveRules.WherePlaced(placement, x, z)));
            if (cannotReach.Count > 0)
                description += ". " + Names(cannotReach) + " cannot reach " + cell + " and fights where they stand";
            if (leftOut.Count > 0)
                description += ". Not fighting: " + string.Join("; ", leftOut);
            description += ". " + MoveRules.StaysDrafted;
            return new Done(description);
        }

        public static ActionResult StoodDown(IReadOnlyList<string> undrafted)
        {
            if (undrafted.Count == 0)
                return new Refused("no colonist drafted by defend or move is still drafted");
            return new Done("undrafted " + Names(undrafted) + "; they go back to their work");
        }

        public static bool ShouldStandDown(int activeHostiles, int defendersDrafted, bool overseerPlays)
        {
            return overseerPlays && activeHostiles == 0 && defendersDrafted > 0;
        }

        public static string OutsideMap(int x, int z, int width, int height)
        {
            return "(" + x + "," + z + ") is outside the map, which runs from (0,0) to (" + (width - 1) + "," + (height - 1) + ")";
        }

        public static string NowhereToStand(int x, int z)
        {
            return "there is no cell to stand on within 3 cells of (" + x + "," + z + ")";
        }

        private static string Names(IReadOnlyList<string> names)
        {
            if (names.Count == 1)
                return names[0];
            return string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
        }
    }
}
