using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Placing
    {
        public static ActionResult Build(Pawn pawn, PlaceBuilding order)
        {
            if (Hands.CannotActNow(pawn) is JobRefused cannotAct)
                return new Refused(cannotAct.Reason);
            Map map = pawn.Map;
            if (map != Find.CurrentMap)
                return new Refused("the colony is not on the map in view, and only that map can be built on");
            var cell = new IntVec3(order.CellX, 0, order.CellZ);
            string where = "(" + order.CellX + "," + order.CellZ + ")";
            if (!cell.InBounds(map))
                return new Refused(where + " is outside the map");
            if (cell.Fogged(map))
                return new Refused(where + " is still unexplored");

            List<(ThingDef Def, BuildableName Name)> candidates = Buildables.AllDefs()
                .Select(each => (each, new BuildableName(each.label, Buildables.Lock(each, map))))
                .ToList();
            BuildingPick pick = BuildCatalog.PickBuilding(order.What, candidates.Select(each => each.Name).ToList());
            if (pick is BuildingRefused refusedBuilding)
                return new Refused(refusedBuilding.Reason);
            string label = ((BuildingFound)pick).Label;
            ThingDef def = candidates.First(each => each.Name.Label == label && each.Name.Lock == null).Def;

            Buildable building = Buildables.Read(def, map, new Dictionary<ThingDef, int>());
            MaterialPick materialPick = BuildCatalog.PickMaterial(building, order.Material);
            if (materialPick is MaterialRefused refusedMaterial)
                return new Refused(refusedMaterial.Reason);
            MaterialChoice material = ((MaterialFound)materialPick).Choice;
            ThingDef? stuff = def.MadeFromStuff ? Buildables.StuffCalled(def, material.Stuff) : null;

            Rot4 rotation = order.Rotation is Facing facing && def.rotatable ? GameRotation(facing) : def.defaultPlacingRot;
            var designator = new RotatedBuildDesignator(def, rotation);
            if (!designator.Visible)
                return new Refused(BuildCatalog.LockRefusal(def.label, new BuildLock(new string[0], new string[0])));
            if (stuff != null)
                designator.SetStuffDef(stuff);

            AcceptanceReport cellCheck = designator.CanDesignateCell(cell);
            CellRect covers = GenAdj.OccupiedRect(cell, rotation, def.Size);
            List<Pawn> builders = map.mapPawns.FreeColonistsSpawned.Where(each => !each.WorkTypeIsDisabled(WorkTypeDefOf.Construction)).ToList();
            var facts = new BuildFacts(
                Label: def.label,
                CellX: order.CellX,
                CellZ: order.CellZ,
                CellRefusal: cellCheck.Accepted ? null : cellCheck.Reason ?? "",
                NeedsBuilding: def.GetStatValueAbstract(StatDefOf.WorkToBuild, stuff) > 0f,
                NobodyCanConstruct: builders.Count == 0,
                NobodyHasConstructionOn: !builders.Any(each => each.workSettings?.WorkIsActive(WorkTypeDefOf.Construction) ?? false),
                SkillNeeded: def.constructionSkillPrerequisite,
                BestSkillLevel: builders.Count == 0 ? 0 : builders.Max(each => each.skills?.GetSkill(SkillDefOf.Construction)?.Level ?? 0),
                Materials: material.Materials)
            {
                Facing = def.rotatable ? FacingOf(rotation) : null,
                Covers = covers.Area > 1 ? new CellSpan(covers.minX, covers.minZ, covers.maxX, covers.maxZ) : null,
            };
            string? refusal = BuildRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);
            designator.DesignateSingleCell(cell);
            return new Done(BuildRules.Placed(facts));
        }

        public static ActionResult MakeZone(Pawn pawn, PlaceZone order)
        {
            if (Hands.CannotActNow(pawn) is JobRefused cannotAct)
                return new Refused(cannotAct.Reason);
            Map map = pawn.Map;
            if (map != Find.CurrentMap)
                return new Refused("the colony is not on the map in view, and only that map can be zoned");
            string? tooBig = ZoneRules.TooBig(order);
            if (tooBig != null)
                return new Refused(tooBig);

            PlaceZone sorted = ZoneRules.Sorted(order);
            Designator_ZoneAdd designator = sorted.Kind == ZoneKind.Growing
                ? new Designator_ZoneAdd_Growing()
                : new Designator_ZoneAddStockpile_Resources();
            var usable = new List<IntVec3>();
            int outsideMap = 0, notSeen = 0, inAZone = 0, blocked = 0, poorSoil = 0;
            for (int x = sorted.FromX; x <= sorted.ToX; x++)
            {
                for (int z = sorted.FromZ; z <= sorted.ToZ; z++)
                {
                    var cell = new IntVec3(x, 0, z);
                    if (!cell.InBounds(map))
                        outsideMap++;
                    else if (cell.Fogged(map))
                        notSeen++;
                    else if (map.zoneManager.ZoneAt(cell) != null)
                        inAZone++;
                    else if (designator.CanDesignateCell(cell).Accepted)
                        usable.Add(cell);
                    else if (sorted.Kind == ZoneKind.Growing && Designator_ZoneAdd.IsZoneableCell(cell, map).Accepted)
                        poorSoil++;
                    else
                        blocked++;
                }
            }

            var cells = new ZoneCells(usable.Count, outsideMap, notSeen, inAZone, blocked, poorSoil);
            var facts = new ZoneFacts(sorted.Kind, sorted.FromX, sorted.FromZ, sorted.ToX, sorted.ToZ, cells,
                NobodyCanGrow: map.mapPawns.FreeColonistsSpawned.All(each => each.WorkTypeIsDisabled(WorkTypeDefOf.Growing)), PlantLabel: "");
            string? refusal = ZoneRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);

            Zone zone = sorted.Kind == ZoneKind.Growing
                ? new Zone_Growing(map.zoneManager)
                : new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
            map.zoneManager.RegisterZone(zone);
            foreach (IntVec3 cell in usable)
                zone.AddCell(cell);
            zone.CheckContiguous();
            if (zone is Zone_Stockpile stockpile)
                stockpile.slotGroup.RemoveHaulDesignationOnStoredThings();
            string plantLabel = zone is Zone_Growing growing ? growing.PlantDefToGrow.label : "";
            return new Done(ZoneRules.Made(facts with { PlantLabel = plantLabel })) { Target = zone is Zone_Stockpile ? new StockpileTarget(zone.ID) : null };
        }

        private static Rot4 GameRotation(Facing facing)
        {
            switch (facing)
            {
                case Facing.East: return Rot4.East;
                case Facing.South: return Rot4.South;
                case Facing.West: return Rot4.West;
                default: return Rot4.North;
            }
        }

        private static Facing FacingOf(Rot4 rotation)
        {
            if (rotation == Rot4.East)
                return Facing.East;
            if (rotation == Rot4.South)
                return Facing.South;
            if (rotation == Rot4.West)
                return Facing.West;
            return Facing.North;
        }
    }
}
