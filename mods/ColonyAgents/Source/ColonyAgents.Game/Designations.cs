using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Designations
    {
        public static ActionResult Mark(Pawn pawn, Designate designate)
        {
            if (Hands.CannotActNow(pawn) is JobRefused cannotAct)
                return new Refused(cannotAct.Reason);
            Map map = pawn.Map;
            if (map != Find.CurrentMap)
                return new Refused("the colony is not on the map in view, and only that map can be marked");
            var cell = new IntVec3(designate.CellX, 0, designate.CellZ);
            string where = "(" + designate.CellX + "," + designate.CellZ + ")";
            if (!cell.InBounds(map))
                return new Refused(where + " is outside the map");
            if (cell.Fogged(map))
                return new Refused(where + " is still unexplored");

            Thing? thing = FindThing(map, designate.Work, cell);
            if (thing == null)
                return new Refused(MarkRules.NothingThere(designate.Work, designate.CellX, designate.CellZ));
            MarkTarget target = Describe(map, designate.Work, thing);
            string? refusal = MarkRules.Refusal(designate.Work, target);
            if (refusal != null)
                return new Refused(refusal);

            Designator designator = DesignatorFor(designate.Work);
            AcceptanceReport gameCheck = designator.CanDesignateThing(thing);
            if (!gameCheck.Accepted)
                return new Refused("the game does not allow marking the " + target.Label + (gameCheck.Reason.NullOrEmpty() ? "" : ": " + gameCheck.Reason.TrimEnd('.')));
            designator.DesignateThing(thing);
            return new Done(MarkRules.Marked(designate.Work, target));
        }

        private static Thing? FindThing(Map map, WorkToMark work, IntVec3 cell)
        {
            switch (work)
            {
                case WorkToMark.Chop:
                case WorkToMark.Harvest:
                    return cell.GetPlant(map);
                default:
                    return cell.GetFirstMineable(map);
            }
        }

        private static MarkTarget Describe(Map map, WorkToMark work, Thing thing)
        {
            bool isTree = thing.def.plant?.IsTree ?? false;
            bool readyNow = true;
            if (thing is Plant plant)
                readyNow = plant.HarvestableNow && (work == WorkToMark.Chop || plant.def.plant.harvestTag == "Standard");
            return new MarkTarget(thing.def.label, thing.Position.x, thing.Position.z, isTree, readyNow, AlreadyMarked(map, work, thing));
        }

        private static bool AlreadyMarked(Map map, WorkToMark work, Thing thing)
        {
            DesignationManager designations = map.designationManager;
            switch (work)
            {
                case WorkToMark.Chop:
                case WorkToMark.Harvest:
                    return designations.DesignationOn(thing, DesignationDefOf.HarvestPlant) != null;
                default:
                    return designations.DesignationAt(thing.Position, DesignationDefOf.Mine) != null
                        || designations.DesignationAt(thing.Position, DesignationDefOf.MineVein) != null;
            }
        }

        private static Designator DesignatorFor(WorkToMark work)
        {
            switch (work)
            {
                case WorkToMark.Chop: return new Designator_PlantsHarvestWood();
                case WorkToMark.Harvest: return new Designator_PlantsHarvest();
                default: return new Designator_Mine();
            }
        }
    }
}
