using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class PenPlacing
    {
        public static ActionResult Build(Map map, PlacePen order)
        {
            string? shapeRefusal = PenRules.ShapeRefusal(order);
            if (shapeRefusal != null)
                return new Refused(shapeRefusal);
            if (map != Find.CurrentMap)
                return new Refused("the colony is not on the map in view, and only that map can be built on");
            ThingDef fenceDef = DefDatabase<ThingDef>.GetNamed("Fence");
            ThingDef gateDef = DefDatabase<ThingDef>.GetNamed("FenceGate");
            ThingDef markerDef = DefDatabase<ThingDef>.GetNamed("PenMarker");
            PenPlan plan = PenRules.Plan(order);

            HashSet<PenCell> standing = plan.Cells.Where(cell => AlreadyStands(map, cell)).ToHashSet();
            bool markerStands = MarkerStands(map, plan.Inside, markerDef);
            int fenceCount = plan.Cells.Count(cell => cell.What == PenPiece.Fence && !standing.Contains(cell));
            int gateCount = plan.Cells.Count(cell => cell.What == PenPiece.Gate && !standing.Contains(cell));
            var counts = new List<(ThingDef Def, int Count)> { (fenceDef, fenceCount), (gateDef, gateCount), (markerDef, markerStands ? 0 : 1) };
            MaterialPick pick = BuildCatalog.PickMaterial(PenBuildable(map, counts), order.Material);
            if (pick is MaterialRefused refusedMaterial)
                return new Refused(refusedMaterial.Reason);
            MaterialChoice material = ((MaterialFound)pick).Choice;
            ThingDef stuff = GenStuff.AllowedStuffsFor(fenceDef).First(each => each.label == material.Stuff);

            var fenceDesignator = new Designator_Build(fenceDef);
            var gateDesignator = new Designator_Build(gateDef);
            var markerDesignator = new Designator_Build(markerDef);
            fenceDesignator.SetStuffDef(stuff);
            gateDesignator.SetStuffDef(stuff);
            markerDesignator.SetStuffDef(stuff);
            List<CheckedPenCell> checkedCells = plan.Cells
                .Select(cell => standing.Contains(cell)
                    ? new CheckedPenCell(cell, AlreadyStands: true, Refusal: null)
                    : new CheckedPenCell(cell, AlreadyStands: false, CellRefusal(map, cell.X, cell.Z, cell.What == PenPiece.Gate ? gateDesignator : fenceDesignator)))
                .ToList();

            List<Pawn> builders = map.mapPawns.FreeColonistsSpawned.Where(each => !each.WorkTypeIsDisabled(WorkTypeDefOf.Construction)).ToList();
            var facts = new PenFacts(
                Inside: plan.Inside,
                Cells: checkedCells,
                MarkerX: plan.MarkerX,
                MarkerZ: plan.MarkerZ,
                MarkerStands: markerStands,
                MarkerRefusal: markerStands ? null : CellRefusal(map, plan.MarkerX, plan.MarkerZ, markerDesignator),
                NobodyCanConstruct: builders.Count == 0,
                NobodyHasConstructionOn: !builders.Any(each => each.workSettings?.WorkIsActive(WorkTypeDefOf.Construction) ?? false),
                Materials: material.Materials);
            string? refusal = PenRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);

            foreach (PenCell cell in PenRules.ToPlace(checkedCells))
                (cell.What == PenPiece.Gate ? gateDesignator : fenceDesignator).DesignateSingleCell(new IntVec3(cell.X, 0, cell.Z));
            if (!markerStands)
                markerDesignator.DesignateSingleCell(new IntVec3(plan.MarkerX, 0, plan.MarkerZ));
            return new Done(PenRules.Placed(facts));
        }

        private static Buildable PenBuildable(Map map, List<(ThingDef Def, int Count)> counts)
        {
            ThingDef fenceDef = counts[0].Def;
            List<MaterialChoice> choices = GenStuff.AllowedStuffsFor(fenceDef)
                .Where(stuff => counts.All(each => stuff.stuffProps.CanMake(each.Def)))
                .Select(stuff => new MaterialChoice(stuff.label, stuff.stuffProps.canSuggestUseDefaultStuff, MaterialsOnMap(map, stuff, counts)))
                .ToList();
            return new Buildable("pen", "", 0, Array.Empty<MaterialAmount>(), GenStuff.DefaultStuffFor(fenceDef)?.label ?? "", choices);
        }

        private static bool AlreadyStands(Map map, PenCell cell)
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
                if (cell.What == PenPiece.Fence && (building.IsFence || (building.holdsRoof && building.passability == Traversability.Impassable)))
                    return true;
            }
            return false;
        }

        private static bool MarkerStands(Map map, CellSpan inside, ThingDef markerDef)
        {
            for (int x = inside.FromX; x <= inside.ToX; x++)
            {
                for (int z = inside.FromZ; z <= inside.ToZ; z++)
                {
                    var position = new IntVec3(x, 0, z);
                    if (!position.InBounds(map))
                        continue;
                    if (position.GetThingList(map).Any(thing => thing.Faction == Faction.OfPlayer && (thing.def == markerDef || thing.def.entityDefToBuild == markerDef)))
                        return true;
                }
            }
            return false;
        }

        private static string? CellRefusal(Map map, int x, int z, Designator_Build designator)
        {
            var position = new IntVec3(x, 0, z);
            if (!position.InBounds(map))
                return "it is outside the map";
            if (position.Fogged(map))
                return "it is still unexplored";
            AcceptanceReport check = designator.CanDesignateCell(position);
            return check.Accepted ? null : check.Reason ?? "";
        }

        private static List<MaterialCount> MaterialsOnMap(Map map, ThingDef stuff, List<(ThingDef Def, int Count)> counts)
        {
            return counts
                .SelectMany(each => each.Def.CostListAdjusted(stuff).Select(cost => (Material: cost.thingDef, Count: cost.count * each.Count)))
                .GroupBy(cost => cost.Material)
                .Select(group => new MaterialCount(group.Key.label, group.Sum(cost => cost.Count), map.listerThings.ThingsOfDef(group.Key).Sum(thing => thing.stackCount)))
                .Where(material => material.Needed > 0)
                .ToList();
        }
    }
}
