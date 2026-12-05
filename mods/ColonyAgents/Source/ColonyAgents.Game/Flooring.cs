using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Flooring
    {
        public static ActionResult Lay(Map map, LayFloor order)
        {
            if (map != Find.CurrentMap)
                return new Refused("the colony is not on the map in view, and only that map can be built on");
            string? tooBig = FloorRules.TooBig(order);
            if (tooBig != null)
                return new Refused(tooBig);

            List<(TerrainDef Def, BuildableName Name)> floors = Buildables.AllFloorDefs()
                .Select(each => (each, new BuildableName(each.label, Buildables.Lock(each, map))))
                .ToList();
            BuildingPick pick = BuildCatalog.PickBuilding(order.What, floors.Select(each => each.Name).ToList(), "floor");
            if (pick is BuildingRefused refusedFloor)
                return new Refused(refusedFloor.Reason);
            string label = ((BuildingFound)pick).Label;
            TerrainDef def = floors.First(each => each.Name.Label == label && each.Name.Lock == null).Def;
            var designator = new Designator_Build(def);
            if (!designator.Visible)
                return new Refused(BuildCatalog.LockRefusal(def.label, new BuildLock(new string[0], new string[0])));

            List<IntVec3> cells;
            CellSpan area;
            bool wholeRoom = true;
            if (order.ToX is int x2 && order.ToZ is int z2)
            {
                wholeRoom = false;
                area = FloorRules.Rectangle(order.CellX, order.CellZ, x2, z2);
                cells = new CellRect(area.FromX, area.FromZ, area.ToX - area.FromX + 1, area.ToZ - area.FromZ + 1).Cells.ToList();
            }
            else
            {
                var cell = new IntVec3(order.CellX, 0, order.CellZ);
                if (!cell.InBounds(map))
                    return new Refused("(" + order.CellX + "," + order.CellZ + ") is outside the map");
                Room? room = cell.GetRoom(map);
                if (room == null || room.TouchesMapEdge || room.IsDoorway)
                    return new Refused(FloorRules.NotInARoom(order.CellX, order.CellZ));
                if (room.CellCount > FloorRules.MostCells)
                    return new Refused(FloorRules.RoomTooBig(order.CellX, order.CellZ, room.CellCount));
                cells = room.Cells.ToList();
                area = new CellSpan(cells.Min(each => each.x), cells.Min(each => each.z), cells.Max(each => each.x), cells.Max(each => each.z));
            }

            var usable = new List<IntVec3>();
            int alreadyLaid = 0, outsideMap = 0, unexplored = 0, blocked = 0;
            BlockedCell? firstBlocked = null;
            foreach (IntVec3 cell in cells)
            {
                if (!cell.InBounds(map))
                    outsideMap++;
                else if (cell.Fogged(map))
                    unexplored++;
                else if (map.terrainGrid.TerrainAt(cell) == def || cell.GetThingList(map).Any(thing => thing.def.entityDefToBuild == def))
                    alreadyLaid++;
                else
                {
                    AcceptanceReport check = designator.CanDesignateCell(cell);
                    if (check.Accepted)
                        usable.Add(cell);
                    else
                    {
                        blocked++;
                        firstBlocked ??= new BlockedCell(cell.x, cell.z, check.Reason ?? "");
                    }
                }
            }

            List<MaterialCount> materials = (def.CostList ?? new List<ThingDefCountClass>())
                .Select(cost => new MaterialCount(cost.thingDef.label, cost.count * usable.Count, Buildables.CountOnMap(map, cost.thingDef)))
                .Where(material => material.Needed > 0)
                .ToList();
            List<Pawn> builders = map.mapPawns.FreeColonistsSpawned.Where(each => !each.WorkTypeIsDisabled(WorkTypeDefOf.Construction)).ToList();
            var facts = new FloorFacts(
                Label: def.label,
                Area: area,
                WholeRoom: wholeRoom,
                Cells: new FloorCells(usable.Count, alreadyLaid, outsideMap, unexplored, blocked, firstBlocked),
                NobodyCanConstruct: builders.Count == 0,
                NobodyHasConstructionOn: !builders.Any(each => each.workSettings?.WorkIsActive(WorkTypeDefOf.Construction) ?? false),
                SkillNeeded: def.constructionSkillPrerequisite,
                BestSkillLevel: builders.Count == 0 ? 0 : builders.Max(each => each.skills?.GetSkill(SkillDefOf.Construction)?.Level ?? 0),
                Materials: materials);
            string? refusal = FloorRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);
            foreach (IntVec3 cell in usable)
                designator.DesignateSingleCell(cell);
            return new Done(FloorRules.Laid(facts));
        }
    }
}
