namespace ColonyAgents.Core
{
    public static class MoveRules
    {
        public const string StaysDrafted = "they stay drafted until stand_down or until no hostile is left on the map";

        public static string? WhyCannotMove(DefenderFacts colonist)
        {
            if (colonist.Downed)
                return colonist.Name + " is down";
            if (colonist.InMentalState)
                return colonist.Name + " is in a mental break";
            if (!colonist.CanBeDrafted)
                return colonist.Name + " cannot be drafted";
            return null;
        }

        public static Done Moved(Placement placement, int askedX, int askedZ, bool hostilesOnMap)
        {
            string description = placement.Name + " is drafted and goes to " + Cell(placement.X, placement.Z);
            if (hostilesOnMap)
                description += ", " + CoverText(placement, askedX, askedZ);
            return new Done(description + "; " + StaysDrafted);
        }

        public static string WherePlaced(Placement placement, int askedX, int askedZ)
        {
            return placement.Name + " at " + Cell(placement.X, placement.Z) + ", " + CoverText(placement, askedX, askedZ);
        }

        public static Done Undrafted(string name)
        {
            return new Done("undrafted " + name + "; they go back to their work");
        }

        public static Refused NotDrafted(string name)
        {
            return new Refused(name + " is not drafted");
        }

        private static string CoverText(Placement placement, int askedX, int askedZ)
        {
            if (placement.Cover.Length == 0)
                return "no cover facing the hostiles within " + CoverRules.SearchRadius + " cells of " + Cell(askedX, askedZ);
            return "behind " + placement.Cover + ", which blocks about " + placement.BlockPercent + "% of shots from the hostiles";
        }

        private static string Cell(int x, int z)
        {
            return "(" + x + "," + z + ")";
        }
    }
}
