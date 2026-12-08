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
            string? shapeRefusal = RoomRules.ShapeRefusal(order);
            if (shapeRefusal != null)
                return new Refused(shapeRefusal);
            return Place(map, RoomRules.Plan(order), order.Material);
        }

        public static ActionResult BuildRow(Map map, PlaceRoomRow order)
        {
            string? shapeRefusal = RoomRules.ShapeRefusal(order);
            if (shapeRefusal != null)
                return new Refused(shapeRefusal);
            return Place(map, RoomRules.Plan(order), order.Material);
        }

        private static ActionResult Place(Map map, RoomPlan plan, string askedMaterial)
        {
            if (map != Find.CurrentMap)
                return new Refused("the colony is not on the map in view, and only that map can be built on");
            ThingDef wallDef = ThingDefOf.Wall;
            ThingDef doorDef = ThingDefOf.Door;

            HashSet<RoomCell> standing = plan.Cells.Where(cell => AlreadyStands(map, cell)).ToHashSet();
            List<RoomCell> notStanding = plan.Cells.Where(cell => !standing.Contains(cell)).ToList();
            int wallCount = notStanding.Count(cell => cell.What == RoomPiece.Wall);
            int doorCount = notStanding.Count(cell => cell.What == RoomPiece.Door);
            MaterialPick pick = BuildCatalog.PickMaterial(RoomBuildable(map, wallDef, doorDef, wallCount, doorCount), askedMaterial);
            if (pick is MaterialRefused refusedMaterial)
                return new Refused(refusedMaterial.Reason);
            MaterialChoice material = ((MaterialFound)pick).Choice;
            ThingDef stuff = GenStuff.AllowedStuffsFor(wallDef).First(each => each.label == material.Stuff);

            var wallDesignator = new Designator_Build(wallDef);
            var doorDesignator = new Designator_Build(doorDef);
            wallDesignator.SetStuffDef(stuff);
            doorDesignator.SetStuffDef(stuff);
            List<CheckedRoomCell> checkedCells = plan.Cells
                .Select(cell => standing.Contains(cell)
                    ? new CheckedRoomCell(cell, AlreadyStands: true, Refusal: null)
                    : new CheckedRoomCell(cell, AlreadyStands: false, CellRefusal(map, cell, cell.What == RoomPiece.Door ? doorDesignator : wallDesignator)))
                .ToList();

            List<Pawn> builders = map.mapPawns.FreeColonistsSpawned.Where(each => !each.WorkTypeIsDisabled(WorkTypeDefOf.Construction)).ToList();
            var facts = new RoomFacts(
                Insides: plan.Insides,
                Cells: checkedCells,
                NobodyCanConstruct: builders.Count == 0,
                NobodyHasConstructionOn: !builders.Any(each => each.workSettings?.WorkIsActive(WorkTypeDefOf.Construction) ?? false),
                SkillNeeded: Math.Max(wallDef.constructionSkillPrerequisite, doorDef.constructionSkillPrerequisite),
                BestSkillLevel: builders.Count == 0 ? 0 : builders.Max(each => each.skills?.GetSkill(SkillDefOf.Construction)?.Level ?? 0),
                Materials: material.Materials)
            {
                BlocksDoor = DoorsOnMap.FirstBlocked(map, CellsOf(notStanding, RoomPiece.Wall), CellsOf(notStanding, RoomPiece.Door)),
            };
            string? refusal = RoomRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);

            foreach (RoomCell cell in RoomRules.ToPlace(checkedCells))
            {
                Designator_Build designator = cell.What == RoomPiece.Door ? doorDesignator : wallDesignator;
                designator.DesignateSingleCell(new IntVec3(cell.X, 0, cell.Z));
            }
            return new Done(RoomRules.Placed(facts));
        }

        private static List<MapCell> CellsOf(List<RoomCell> cells, RoomPiece piece)
        {
            return cells.Where(cell => cell.What == piece).Select(cell => new MapCell(cell.X, cell.Z)).ToList();
        }

        private static Buildable RoomBuildable(Map map, ThingDef wallDef, ThingDef doorDef, int wallCount, int doorCount)
        {
            List<MaterialChoice> choices = GenStuff.AllowedStuffsFor(wallDef)
                .Where(stuff => stuff.stuffProps.CanMake(doorDef))
                .Select(stuff => new MaterialChoice(stuff.label, stuff.stuffProps.canSuggestUseDefaultStuff, MaterialsOnMap(map, wallDef, doorDef, stuff, wallCount, doorCount)))
                .ToList();
            return new Buildable("room", "", 0, Array.Empty<MaterialAmount>(), GenStuff.DefaultStuffFor(wallDef)?.label ?? "", choices);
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
                if (cell.What == RoomPiece.Wall && building.holdsRoof && building.passability == Traversability.Impassable)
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
