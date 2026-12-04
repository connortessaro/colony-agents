using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class RoomPlacing
    {
        public static ActionResult Build(Map map, PlaceRoom order)
        {
            string? sizeRefusal = RoomRules.SizeRefusal(order);
            if (sizeRefusal != null)
                return new Refused(sizeRefusal);
            if (map != Find.CurrentMap)
                return new Refused("the colony is not on the map in view, and only that map can be built on");
            ThingDef? wallDef = DefDatabase<ThingDef>.GetNamedSilentFail(BuildRules.DefName(BuildingKind.Wall));
            ThingDef? doorDef = DefDatabase<ThingDef>.GetNamedSilentFail(BuildRules.DefName(BuildingKind.Door));
            if (wallDef == null || doorDef == null)
                return new Refused("the game has no wall or no door");

            IReadOnlyList<RoomCell> cells = RoomRules.Cells(order);
            HashSet<RoomCell> standing = cells.Where(cell => AlreadyStands(map, cell)).ToHashSet();
            List<RoomCell> notStanding = cells.Where(cell => !standing.Contains(cell)).ToList();
            int wallCount = notStanding.Count(cell => cell.What == BuildingKind.Wall);
            int doorCount = notStanding.Count(cell => cell.What == BuildingKind.Door);
            ThingDef stuff = StuffWithEnoughOnMap(map, wallDef, doorDef, wallCount, doorCount);

            var wallDesignator = new Designator_Build(wallDef);
            var doorDesignator = new Designator_Build(doorDef);
            wallDesignator.SetStuffDef(stuff);
            doorDesignator.SetStuffDef(stuff);
            List<CheckedRoomCell> checkedCells = cells
                .Select(cell => standing.Contains(cell)
                    ? new CheckedRoomCell(cell, AlreadyStands: true, Refusal: null)
                    : new CheckedRoomCell(cell, AlreadyStands: false, CellRefusal(map, cell, cell.What == BuildingKind.Door ? doorDesignator : wallDesignator)))
                .ToList();

            List<Pawn> builders = map.mapPawns.FreeColonistsSpawned.Where(each => !each.WorkTypeIsDisabled(WorkTypeDefOf.Construction)).ToList();
            var facts = new RoomFacts(
                Room: order,
                Cells: checkedCells,
                NobodyCanConstruct: builders.Count == 0,
                NobodyHasConstructionOn: !builders.Any(each => each.workSettings?.WorkIsActive(WorkTypeDefOf.Construction) ?? false),
                SkillNeeded: Math.Max(wallDef.constructionSkillPrerequisite, doorDef.constructionSkillPrerequisite),
                BestSkillLevel: builders.Count == 0 ? 0 : builders.Max(each => each.skills?.GetSkill(SkillDefOf.Construction)?.Level ?? 0),
                Materials: MaterialsOnMap(map, wallDef, doorDef, stuff, wallCount, doorCount));
            string? refusal = RoomRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);

            foreach (RoomCell cell in RoomRules.ToPlace(checkedCells))
            {
                Designator_Build designator = cell.What == BuildingKind.Door ? doorDesignator : wallDesignator;
                designator.DesignateSingleCell(new IntVec3(cell.X, 0, cell.Z));
            }
            return new Done(RoomRules.Placed(facts));
        }

        private static bool AlreadyStands(Map map, RoomCell cell)
        {
            var position = new IntVec3(cell.X, 0, cell.Z);
            if (!position.InBounds(map))
                return false;
            foreach (Thing thing in position.GetThingList(map))
            {
                bool planned = thing.def.entityDefToBuild != null;
                if (planned && thing.Faction != Faction.OfPlayer)
                    continue;
                if (!((planned ? thing.def.entityDefToBuild : thing.def) is ThingDef building))
                    continue;
                if (building.IsDoor)
                    return true;
                if (cell.What == BuildingKind.Wall && building.holdsRoof && building.passability == Traversability.Impassable)
                    return true;
            }
            return false;
        }

        private static string? CellRefusal(Map map, RoomCell cell, Designator_Build designator)
        {
            var position = new IntVec3(cell.X, 0, cell.Z);
            if (!position.InBounds(map))
                return "it is outside the map";
            if (position.Fogged(map))
                return "it is still unexplored";
            AcceptanceReport check = designator.CanDesignateCell(position);
            return check.Accepted ? null : check.Reason ?? "";
        }

        private static ThingDef StuffWithEnoughOnMap(Map map, ThingDef wallDef, ThingDef doorDef, int wallCount, int doorCount)
        {
            ThingDef defaultStuff = GenStuff.DefaultStuffFor(wallDef);
            IEnumerable<ThingDef> otherStuff = DefDatabase<ThingDef>.AllDefs
                .Where(def => def.IsStuff && def != defaultStuff && def.stuffProps.canSuggestUseDefaultStuff && def.stuffProps.CanMake(wallDef) && def.stuffProps.CanMake(doorDef))
                .OrderByDescending(def => CountOnMap(map, def));
            ThingDef? enough = new[] { defaultStuff }.Concat(otherStuff)
                .FirstOrDefault(stuff => MaterialsOnMap(map, wallDef, doorDef, stuff, wallCount, doorCount).All(material => material.OnMap >= material.Needed));
            return enough ?? defaultStuff;
        }

        private static List<MaterialCount> MaterialsOnMap(Map map, ThingDef wallDef, ThingDef doorDef, ThingDef stuff, int wallCount, int doorCount)
        {
            IEnumerable<(ThingDef Material, int Count)> wallCosts = wallDef.CostListAdjusted(stuff).Select(cost => (cost.thingDef, cost.count * wallCount));
            IEnumerable<(ThingDef Material, int Count)> doorCosts = doorDef.CostListAdjusted(stuff).Select(cost => (cost.thingDef, cost.count * doorCount));
            return wallCosts.Concat(doorCosts)
                .GroupBy(cost => cost.Material)
                .Select(group => new MaterialCount(group.Key.label, group.Sum(cost => cost.Count), CountOnMap(map, group.Key)))
                .Where(material => material.Needed > 0)
                .ToList();
        }

        private static int CountOnMap(Map map, ThingDef material)
        {
            return map.listerThings.ThingsOfDef(material).Sum(thing => thing.stackCount);
        }
    }
}
