using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Farming
    {
        private const string FarmPlant = "Plant_Rice";

        public static IReadOnlyList<SoilPatch> BestSoil(Map map, IntVec3 center, int most)
        {
            if (map != Find.CurrentMap)
                return Array.Empty<SoilPatch>();
            return SoilFinder.Best(UsableSoil(map, center), center.x, center.z, most);
        }

        public static ActionResult StartFarmNear(Map map, IntVec3 center)
        {
            if (map != Find.CurrentMap)
                return new Refused("the colony is not on the map in view, and only that map can be zoned");
            Zone_Growing? existing = map.zoneManager.AllZones.OfType<Zone_Growing>().FirstOrDefault();
            if (existing != null)
                return new Refused(FarmRules.AlreadyHaveFarm(existing.CellCount, existing.Cells.Min(cell => cell.x), existing.Cells.Min(cell => cell.z)));

            HashSet<(int X, int Z)> usable = UsableSoil(map, center);
            SoilPatch? patch = SoilFinder.Best(usable, center.x, center.z, 1).FirstOrDefault();
            if (patch == null)
                return new Refused(FarmRules.NoSoil());

            var farm = new Zone_Growing(map.zoneManager);
            map.zoneManager.RegisterZone(farm);
            for (int x = patch.FromX; x <= patch.ToX; x++)
                for (int z = patch.FromZ; z <= patch.ToZ; z++)
                    if (usable.Contains((x, z)))
                        farm.AddCell(new IntVec3(x, 0, z));
            farm.CheckContiguous();
            ThingDef? rice = DefDatabase<ThingDef>.GetNamedSilentFail(FarmPlant);
            if (rice != null)
                farm.SetPlantDefToGrow(rice);

            Pawn? grower = BestGrower(map);
            grower?.workSettings?.SetPriority(WorkTypeDefOf.Growing, 1);
            return new Done(FarmRules.Started(patch, farm.PlantDefToGrow.label, grower?.Name.ToStringShort));
        }

        private static HashSet<(int X, int Z)> UsableSoil(Map map, IntVec3 center)
        {
            var designator = new Designator_ZoneAdd_Growing();
            var usable = new HashSet<(int X, int Z)>();
            int reach = SoilFinder.MostCellsAway;
            for (int x = center.x - reach; x <= center.x + reach; x++)
            {
                for (int z = center.z - reach; z <= center.z + reach; z++)
                {
                    var cell = new IntVec3(x, 0, z);
                    if (!cell.InBounds(map) || cell.Fogged(map) || map.zoneManager.ZoneAt(cell) != null || cell.GetFirstItem(map) != null)
                        continue;
                    if (designator.CanDesignateCell(cell).Accepted)
                        usable.Add((x, z));
                }
            }
            return usable;
        }

        private static Pawn? BestGrower(Map map)
        {
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned.ToList();
            string? name = FarmRules.BestGrower(colonists.Select(colonist => new GrowerCandidate(
                colonist.Name.ToStringShort,
                colonist.skills?.GetSkill(SkillDefOf.Plants)?.Level ?? 0,
                !colonist.WorkTypeIsDisabled(WorkTypeDefOf.Growing))));
            return colonists.FirstOrDefault(colonist => colonist.Name.ToStringShort == name);
        }
    }
}
