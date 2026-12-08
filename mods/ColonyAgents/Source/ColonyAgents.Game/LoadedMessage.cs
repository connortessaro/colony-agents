using Verse;

namespace ColonyAgents.Game
{
    [StaticConstructorOnStartup]
    public static class LoadedMessage
    {
        static LoadedMessage()
        {
            Log.Message("[ColonyAgents] loaded");
        }
    }
}
