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
        private const int TicksBetweenWrites = 250;

        public StateFileComponent(Verse.Game game)
        {
        }

        public static string StateFilePath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "colony-agents", "data", "state.json");
        }

        public override void LoadedGame()
        {
            WriteNow();
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % TicksBetweenWrites == 0)
                WriteNow();
        }

        internal static void WriteNow()
        {
            Map? home = Find.AnyPlayerHomeMap;
            if (home != null)
                Write(ReadState(home, Find.TickManager.TicksGame));
        }

        private static ColonyState ReadState(Map home, int tick)
        {
            ResourceCounter counter = home.resourceCounter;
            List<Zone_Growing> farms = home.zoneManager.AllZones.OfType<Zone_Growing>().ToList();
            return new ColonyState(
                Tick: tick,
                UsableMeals: FoodReader.Supply(home).UsableMeals,
                Medicine: counter.AllCountedAmounts.Where(counted => counted.Key.IsMedicine).Sum(counted => counted.Value),
                Silver: counter.Silver,
                Wood: counter.GetCount(ThingDefOf.WoodLog),
                Steel: counter.GetCount(ThingDefOf.Steel),
                GrowingCells: farms.Sum(farm => farm.CellCount),
                CropsSown: farms.Sum(farm => farm.Cells.Count(cell => cell.GetPlant(home)?.def == farm.PlantDefToGrow)))
            {
                MindsStoppedBecause = Current.Game.GetComponent<MindsComponent>()?.StoppedBecause ?? "",
                ActiveThreats = home.attackTargetsCache.TargetsHostileToColony.Count(target => GenHostility.IsActiveThreatToPlayer(target)),
                BurningCells = Firefighting.GroundFires(home).Count(),
                Colonists = home.mapPawns.FreeColonistsSpawned.Select(ReadCondition).ToList(),
                RoofedBedrooms = home.regionGrid.AllRooms.Count(IsRoofedBedroom),
                MealBills = home.listerBuildings.allBuildingsColonist.OfType<IBillGiver>().Sum(MealBillsAt),
                Deaths = PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead
                    .Where(pawn => pawn.Dead && pawn.Faction == Faction.OfPlayer && pawn.RaceProps.Humanlike)
                    .Distinct()
                    .Select(ReadDeath)
                    .ToList(),
            };
        }

        private static bool IsRoofedBedroom(Room room)
        {
            return (room.Role == RoomRoleDefOf.Bedroom || room.Role == RoomRoleDefOf.Barracks) && !room.TouchesMapEdge && room.OpenRoofCount == 0;
        }

        private static int MealBillsAt(IBillGiver bench)
        {
            return bench.BillStack.Bills.OfType<Bill_Production>().Count(bill => !bill.suspended && bill.recipe.ProducedThingDef?.ingestible?.IsMeal == true);
        }

        private static ColonistDeath ReadDeath(Pawn dead)
        {
            HediffDef? lethal = dead.health.hediffSet.hediffs
                .FirstOrDefault(hediff => hediff.def.lethalSeverity > 0f && hediff.Severity >= hediff.def.lethalSeverity)?.def;
            DeathCause cause = lethal == HediffDefOf.Hypothermia ? DeathCause.Cold
                : lethal == HediffDefOf.Heatstroke ? DeathCause.Heat
                : lethal == HediffDefOf.Malnutrition ? DeathCause.Hunger
                : DeathCause.Other;
            return new ColonistDeath(dead.Name.ToStringShort, cause);
        }

        private static ColonistCondition ReadCondition(Pawn pawn)
        {
            return new ColonistCondition(
                Name: pawn.Name.ToStringShort,
                Downed: pawn.Downed,
                Drafted: pawn.Drafted,
                MentalState: pawn.MentalStateDef?.label ?? "",
                UntendedWounds: pawn.health.hediffSet.hediffs.Count(hediff => (hediff is Hediff_Injury || hediff is Hediff_MissingPart) && hediff.TendableNow()))
            {
                Hunger = pawn.needs?.food?.CurCategory.ToString() ?? "",
            };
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
