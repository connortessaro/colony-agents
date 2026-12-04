using System;
using System.IO;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public class StateFileComponent : GameComponent
    {
        private const int TicksBetweenWrites = 2500;

        public StateFileComponent(Verse.Game game)
        {
        }

        public static string StateFilePath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "colony-agents", "state.json");
        }

        public override void GameComponentTick()
        {
            int tick = Find.TickManager.TicksGame;
            if (tick % TicksBetweenWrites != 0)
                return;
            Map? home = Find.AnyPlayerHomeMap;
            if (home == null)
                return;
            Write(ReadState(home.resourceCounter, tick));
        }

        private static ColonyState ReadState(ResourceCounter counter, int tick)
        {
            return new ColonyState(
                Tick: tick,
                Meals: counter.AllCountedAmounts.Where(counted => counted.Key.IsIngestible && counted.Key.ingestible.IsMeal).Sum(counted => counted.Value),
                Medicine: counter.AllCountedAmounts.Where(counted => counted.Key.IsMedicine).Sum(counted => counted.Value),
                Silver: counter.Silver,
                Wood: counter.GetCount(ThingDefOf.WoodLog),
                Steel: counter.GetCount(ThingDefOf.Steel));
        }

        private static void Write(ColonyState state)
        {
            try
            {
                string path = StateFilePath();
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string halfWritten = path + ".writing";
                File.WriteAllText(halfWritten, state.JsonText());
                File.Move(halfWritten, path, true);
            }
            catch (Exception error)
            {
                Log.Message("[ColonyAgents] cannot write the state file: " + error.Message);
            }
        }
    }
}
