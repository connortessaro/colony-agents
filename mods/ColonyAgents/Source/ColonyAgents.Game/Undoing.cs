using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Undoing
    {
        public static ActionResult MarkToDeconstruct(Map map, DeconstructBuildings order)
        {
            if (map != Find.CurrentMap)
                return new Refused("the colony is not on the map in view, and only that map can take an order to deconstruct");
            if (!TryRectangle(map, order.Cells, out CellRect rectangle, out string refusal))
                return new Refused(refusal);
            var designator = new Designator_Deconstruct();
            List<Building> buildings = order.Cells.IsOneCell ? BuildingsTopFirst(map, rectangle.minX, rectangle.minZ) : ColonyBuildingsIn(map, rectangle);
            List<StandingBuilding> found = buildings.Select(building => Standing(map, designator, building)).ToList();
            DeconstructPlan plan = DeconstructRules.Plan(order.Cells, found);
            if (plan is DeconstructRefused refused)
                return new Refused(refused.Reason);
            var toDeconstruct = (BuildingsToDeconstruct)plan;
            foreach (StandingBuilding each in toDeconstruct.Buildings)
                designator.DesignateThing(buildings[found.FindIndex(standing => ReferenceEquals(standing, each))]);
            return new Done(toDeconstruct.Done);
        }

        public static ActionResult Cancel(Map map, CancelPlans order)
        {
            if (!TryRectangle(map, order.Cells, out CellRect rectangle, out string refusal))
                return new Refused(refusal);
            List<Thing> plans = rectangle.Cells
                .SelectMany(cell => map.thingGrid.ThingsAt(cell))
                .Where(thing => thing.Faction == Faction.OfPlayer && (thing is Frame || thing is Blueprint))
                .Distinct()
                .ToList();
            ActionResult result = UndoRules.Cancelled(order.Cells, plans.Select(thing => new PlannedBuilding(thing.def.entityDefToBuild?.label ?? thing.def.label, thing is Frame)).ToList());
            foreach (Thing thing in plans)
                thing.Destroy(DestroyMode.Cancel);
            return result;
        }

        public static ActionResult RemoveMarks(Map map, Unmark order)
        {
            if (!TryRectangle(map, order.Cells, out CellRect rectangle, out string refusal))
                return new Refused(refusal);
            List<Designation> marks = map.designationManager.AllDesignations
                .Where(mark => mark.def.designateCancelable && rectangle.Contains(mark.target.HasThing ? mark.target.Thing.Position : mark.target.Cell))
                .ToList();
            ActionResult result = UndoRules.Unmarked(order.Cells, marks.Select(mark => mark.def.defName).ToList());
            foreach (Designation mark in marks)
                map.designationManager.RemoveDesignation(mark);
            return result;
        }

        public static ActionResult DeleteArea(Map map, List<Pawn> colonists, DeleteArea order)
        {
            AreaPick pick = AreaRules.PickToDelete(order.Area, Routines.Areas(map));
            if (pick is AreaRefused refused)
                return new Refused(refused.Reason);
            Area area = Routines.AreaLabeled(map, ((ExistingArea)pick).Label);
            List<string> letGo = colonists
                .Where(pawn => pawn.playerSettings?.AreaRestrictionInPawnCurrentMap == area)
                .Select(pawn => pawn.Name.ToStringShort)
                .ToList();
            string label = area.Label;
            area.Delete();
            return new Done(AreaRules.Deleted(label, letGo));
        }

        private static bool TryRectangle(Map map, CellRectangle cells, out CellRect rectangle, out string refusal)
        {
            rectangle = CellRect.FromLimits(cells.FromX, cells.FromZ, cells.ToX, cells.ToZ).ClipInsideMap(map);
            refusal = rectangle.IsEmpty
                ? "no cell " + cells.Where + " is on the map, which runs from (0,0) to (" + (map.Size.x - 1) + "," + (map.Size.z - 1) + ")"
                : "";
            return refusal.Length == 0;
        }

        private static List<Building> BuildingsTopFirst(Map map, int x, int z)
        {
            var cell = new IntVec3(x, 0, z);
            if (cell.Fogged(map))
                return new List<Building>();
            return map.thingGrid.ThingsAt(cell)
                .OfType<Building>()
                .Where(building => !(building is Frame))
                .OrderByDescending(building => building.def.altitudeLayer)
                .ToList();
        }

        private static List<Building> ColonyBuildingsIn(Map map, CellRect rectangle)
        {
            return rectangle.Cells
                .Where(cell => !cell.Fogged(map))
                .SelectMany(cell => map.thingGrid.ThingsAt(cell))
                .OfType<Building>()
                .Where(building => !(building is Frame) && building.Faction == Faction.OfPlayer)
                .Distinct()
                .ToList();
        }

        private static StandingBuilding Standing(Map map, Designator_Deconstruct designator, Building building)
        {
            string label = GenLabel.ThingLabel(building.def, building.Stuff);
            int x = building.Position.x;
            int z = building.Position.z;
            if (building.def.building?.isNaturalRock == true)
                return new StandingBuilding(label, x, z, DeconstructCheck.NaturalRock);
            if (map.designationManager.DesignationOn(building, DesignationDefOf.Deconstruct) != null)
                return new StandingBuilding(label, x, z, DeconstructCheck.AlreadyMarked);
            AcceptanceReport check = designator.CanDesignateThing(building);
            return check.Accepted
                ? new StandingBuilding(label, x, z, DeconstructCheck.Allowed)
                : new StandingBuilding(label, x, z, DeconstructCheck.GameRefuses, check.Reason ?? "");
        }
    }
}
