namespace ColonyAgents.Core
{
    public static class HuntRules
    {
        public static string NoneInSight(string label, int cellsAway)
        {
            return "no wild " + label + " is in sight: the nearest is " + cellsAway + " cells away. Use designate hunt with its cell";
        }

        public static string NoneOnTheMap(string label)
        {
            return "no wild " + label + " is on the map";
        }
    }
}
