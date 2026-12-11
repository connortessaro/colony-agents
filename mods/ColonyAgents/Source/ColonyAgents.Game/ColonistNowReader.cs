using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class ColonistNowReader
    {
        public static ColonistNow Read(Pawn pawn)
        {
            return new ColonistNow(
                Dead: pawn.Dead,
                InColony: pawn.Faction == Faction.OfPlayer && pawn.MapHeld != null,
                Downed: pawn.Downed,
                InMentalBreak: pawn.InMentalState,
                Drafted: pawn.Drafted,
                PlayerOrderedJobId: pawn.CurJob is { playerForced: true } job ? job.loadID : null);
        }
    }
}
