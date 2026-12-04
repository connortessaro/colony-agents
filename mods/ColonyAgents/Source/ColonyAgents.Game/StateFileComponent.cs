using System;
using System.Collections.Generic;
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
            Write(ReadState(home, tick));
        }

        private static ColonyState ReadState(Map home, int tick)
        {
            ResourceCounter counter = home.resourceCounter;
            List<Zone_Growing> farms = home.zoneManager.AllZones.OfType<Zone_Growing>().ToList();
            return new ColonyState(
                Tick: tick,
                UsableMeals: UsableMeals.Count(MealStacks(home)),
                Medicine: counter.AllCountedAmounts.Where(counted => counted.Key.IsMedicine).Sum(counted => counted.Value),
                Silver: counter.Silver,
                Wood: counter.GetCount(ThingDefOf.WoodLog),
                Steel: counter.GetCount(ThingDefOf.Steel),
                GrowingCells: farms.Sum(farm => farm.CellCount),
                CropsSown: farms.Sum(farm => farm.Cells.Count(cell => cell.GetPlant(home)?.def == farm.PlantDefToGrow)));
        }

        private static IEnumerable<MealStack> MealStacks(Map home)
        {
            foreach (Thing meal in home.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver).Where(IsMeal))
                yield return new MealStack(meal.stackCount, Fogged: meal.Position.Fogged(home), Forbidden: meal.IsForbidden(Faction.OfPlayer), NotFresh: meal.IsNotFresh());
            foreach (Pawn colonist in home.mapPawns.FreeColonistsSpawned)
            {
                IEnumerable<Thing> heldThings = colonist.inventory.innerContainer.Concat(colonist.carryTracker.innerContainer);
                foreach (Thing meal in heldThings.Where(IsMeal))
                    yield return new MealStack(meal.stackCount, Fogged: false, Forbidden: false, NotFresh: meal.IsNotFresh());
            }
        }

        private static bool IsMeal(Thing thing)
        {
            return thing.def.IsIngestible && thing.def.ingestible.IsMeal;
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
