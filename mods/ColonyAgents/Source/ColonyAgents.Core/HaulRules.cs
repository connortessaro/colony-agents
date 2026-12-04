namespace ColonyAgents.Core
{
    public static class HaulRules
    {
        public static string AlreadyInAStockpile(string label)
        {
            return "the " + label + " already lies in a stockpile, so there is nothing to haul";
        }

        public static string NoStockpileTakes(string label)
        {
            return "no stockpile takes the " + label + ", and you cannot change what a stockpile takes";
        }

        public static string EveryStockpileFull(string label)
        {
            return "every stockpile that takes the " + label + " is full";
        }
    }
}
