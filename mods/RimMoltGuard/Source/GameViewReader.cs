using RimMolt.Bridge;
using RimWorld;
using Verse;

namespace RimMoltGuard
{
    public static class GameViewReader
    {
        public static GameView Read()
        {
            GameView view = new GameView { HostileCount = ThreatMonitor.HostileCount() };
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn pawn in map.mapPawns.FreeColonistsSpawned)
                {
                    view.Colonists.Add(new ColonistView
                    {
                        Id = pawn.ThingID,
                        Name = pawn.LabelShort,
                        Position = new MapCell(map.uniqueID, pawn.Position.x, pawn.Position.z),
                        Health = pawn.health.summaryHealth.SummaryHealthPercent,
                        Downed = pawn.Downed,
                        InMentalState = pawn.InMentalState,
                    });
                }
                foreach (Thing fire in map.listerThings.ThingsOfDef(ThingDefOf.Fire))
                {
                    view.Fires.Add(new MapCell(map.uniqueID, fire.Position.x, fire.Position.z));
                }
            }
            return view;
        }
    }
}
