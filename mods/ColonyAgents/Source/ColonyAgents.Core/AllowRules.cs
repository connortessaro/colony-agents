namespace ColonyAgents.Core
{
    public static class AllowRules
    {
        public static string NoItemOnTheMap(string label)
        {
            return "no item named " + label + " on the map";
        }

        public static string NoneForbidden(string label)
        {
            return "the " + label + " on the map is not forbidden";
        }

        public static string Allowed(string label, int stackCount)
        {
            string stack = stackCount > 1 ? label + " x" + stackCount : label;
            return "allowed " + stack + ", so anyone may take it";
        }
    }
}
