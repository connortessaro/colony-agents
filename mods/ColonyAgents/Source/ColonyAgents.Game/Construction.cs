using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Construction
    {
        private const string NotInView = "you are not on the map in view, and only that map can be built on";
        private const int NearestFitRadius = 8;

        public static ActionResult Build(Pawn pawn, PlaceBuilding order)
        {
            Map? map = pawn.MapHeld;
            if (map == null)
                return new Refused("you are not on a map");
            if (map != Find.CurrentMap)
                return new Refused(NotInView);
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
            Builders builders = Builders.Of(map);
            var facts = new BuildFacts(
                Label: def.label,
                CellX: order.CellX,
                CellZ: order.CellZ,
                CellRefusal: cellCheck.Accepted ? null : cellCheck.Reason ?? "",
                NeedsBuilding: def.GetStatValueAbstract(StatDefOf.WorkToBuild, stuff) > 0f,
                NobodyCanConstruct: builders.Able.Count == 0,
                NobodyHasConstructionOn: !builders.AnyWithConstructionOn,
                SkillNeeded: def.constructionSkillPrerequisite,
                BestSkillLevel: builders.BestSkill,
                Materials: material.Materials)
            {
                Facing = def.rotatable ? FacingOf(rotation) : null,
                Covers = covers.Area > 1 ? new CellBox(covers.minX, covers.minZ, covers.maxX, covers.maxZ) : null,
                BlocksDoor = BlockedDoorAt(map, def, cell, rotation),
                NearestFit = cellCheck.Accepted ? null : NearestFit(map, designator, def, cell, rotation),
            };
            string? refusal = BuildRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);
            designator.DesignateSingleCell(cell);
            return new Done(BuildRules.Placed(facts));
        }

        private static BlockedDoor? BlockedDoorAt(Map map, ThingDef def, IntVec3 cell, Rot4 rotation)
        {
            List<MapCell> covered = GenAdj.OccupiedRect(cell, rotation, def.Size).Cells.Select(each => new MapCell(each.x, each.z)).ToList();
            return DoorsOnMap.FirstBlocked(map, def.passability == Traversability.Impassable ? covered : new List<MapCell>(), def.IsDoor ? covered : new List<MapCell>());
        }

        private static MapCell? NearestFit(Map map, RotatedBuildDesignator designator, ThingDef def, IntVec3 asked, Rot4 rotation)
        {
            return GenRadial.RadialCellsAround(asked, NearestFitRadius, useCenter: false)
                .Where(candidate => candidate.InBounds(map) && !candidate.Fogged(map) && designator.CanDesignateCell(candidate).Accepted && BlockedDoorAt(map, def, candidate, rotation) == null)
                .Select(candidate => new MapCell(candidate.x, candidate.z))
                .FirstOrDefault();
        }

        public static int BestConstructionSkill(Map map)
        {
            return Builders.Of(map).BestSkill;
        }

        public static ActionResult BuildRoom(Pawn pawn, PlaceRoom order)
        {
            Map? map = pawn.MapHeld;
            if (map == null)
                return new Refused("you are not on a map");
            if (map != Find.CurrentMap)
                return new Refused(NotInView);
            string? shapeRefusal = RoomRules.ShapeRefusal(order);
            if (shapeRefusal != null)
                return new Refused(shapeRefusal);

            RoomPlan plan = RoomRules.Plan(order);
            ThingDef wallDef = ThingDefOf.Wall;
            ThingDef doorDef = ThingDefOf.Door;
            HashSet<RoomCell> standing = plan.Cells.Where(cell => AlreadyStands(map, cell)).ToHashSet();
            List<RoomCell> notStanding = plan.Cells.Where(cell => !standing.Contains(cell)).ToList();
            int wallCount = notStanding.Count(cell => cell.What == RoomPiece.Wall);
            int doorCount = notStanding.Count(cell => cell.What == RoomPiece.Door);
            MaterialPick pick = BuildCatalog.PickMaterial(RoomBuildable(map, wallDef, doorDef, wallCount, doorCount), order.Material);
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

            Builders builders = Builders.Of(map);
            var facts = new RoomFacts(
                Insides: plan.Insides,
                Cells: checkedCells,
                NobodyCanConstruct: builders.Able.Count == 0,
                NobodyHasConstructionOn: !builders.AnyWithConstructionOn,
                SkillNeeded: Math.Max(wallDef.constructionSkillPrerequisite, doorDef.constructionSkillPrerequisite),
                BestSkillLevel: builders.BestSkill,
                Materials: material.Materials)
            {
                BlocksDoor = DoorsOnMap.FirstBlocked(map, CellsOf(notStanding, RoomPiece.Wall), CellsOf(notStanding, RoomPiece.Door)),
                WallsIn = WithMaterialThatSuffices(map, RoomRules.WallIn(order, cell => RingSpotAt(map, cell, stuff, cell.What == RoomPiece.Door ? doorDesignator : wallDesignator)), order.Material),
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

        private sealed record Builders(List<Pawn> Able, bool AnyWithConstructionOn, int BestSkill)
        {
            public static Builders Of(Map map)
            {
                List<Pawn> able = map.mapPawns.FreeColonistsSpawned.Where(each => !each.WorkTypeIsDisabled(WorkTypeDefOf.Construction)).ToList();
                return new Builders(
                    able,
                    able.Any(each => each.workSettings?.WorkIsActive(WorkTypeDefOf.Construction) ?? false),
                    able.Count == 0 ? 0 : able.Max(each => each.skills?.GetSkill(SkillDefOf.Construction)?.Level ?? 0));
            }
        }

        private static List<MapCell> CellsOf(List<RoomCell> cells, RoomPiece piece)
        {
            return cells.Where(cell => cell.What == piece).Select(cell => new MapCell(cell.X, cell.Z)).ToList();
        }

        private static Buildable RoomBuildable(Map map, ThingDef wallDef, ThingDef doorDef, int wallCount, int doorCount)
        {
            List<MaterialChoice> choices = GenStuff.AllowedStuffsFor(wallDef)
                .Where(stuff => stuff.stuffProps.CanMake(doorDef))
                .Select(stuff => new MaterialChoice(stuff.label, stuff.stuffProps.canSuggestUseDefaultStuff, RoomMaterials(map, wallDef, doorDef, stuff, wallCount, doorCount)))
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

        private static WallingIn? WithMaterialThatSuffices(Map map, WallingIn? walling, string asked)
        {
            if (walling == null)
                return null;
            List<RoomCell> toBuild = RoomRules.Plan(walling.Room).Cells.Where(cell => !AlreadyStands(map, cell)).ToList();
            Buildable room = RoomBuildable(map, ThingDefOf.Wall, ThingDefOf.Door, toBuild.Count(cell => cell.What == RoomPiece.Wall), toBuild.Count(cell => cell.What == RoomPiece.Door));
            return walling with { Room = walling.Room with { Material = BuildCatalog.MaterialThatSuffices(room, asked) } };
        }

        private static RingSpot RingSpotAt(Map map, RoomCell cell, ThingDef stuff, Designator_Build designator)
        {
            if (AlreadyStands(map, cell) || CellRefusal(map, cell, designator) == null)
                return new FreeRingSpot();
            var position = new IntVec3(cell.X, 0, cell.Z);
            if (!position.InBounds(map) || position.Fogged(map))
                return new UnbuildableRingSpot();
            ThingDef piece = cell.What == RoomPiece.Door ? ThingDefOf.Door : ThingDefOf.Wall;
            Thing? inTheWay = position.GetThingList(map).FirstOrDefault(thing => IsBuildingOrPlan(thing) && !GenConstruct.CanPlaceBlueprintOver(piece, thing.def, stuff, thing.Stuff))
                ?? InteractionSpotOwner(map, position);
            ThingDef? built = inTheWay == null ? null : BuiltDef(inTheWay);
            if (inTheWay == null || built == null || !CanBeWalledIn(built))
                return new UnbuildableRingSpot();
            List<IntVec3> takes = inTheWay.OccupiedRect().Cells.ToList();
            if (built.HasSingleOrMultipleInteractionCells)
                takes.AddRange(ThingUtility.InteractionCellsWhenAt(built, inTheWay.Position, inTheWay.Rotation, map));
            return new BuildingOnRing(
                built.label,
                Find.ActiveLanguageWorker.Pluralize(built.label),
                new CellBox(takes.Min(each => each.x), takes.Min(each => each.z), takes.Max(each => each.x), takes.Max(each => each.z)));
        }

        private static Thing? InteractionSpotOwner(Map map, IntVec3 position)
        {
            foreach (IntVec3 neighbor in GenAdj.CardinalDirections.Select(offset => position + offset).Where(each => each.InBounds(map)))
            {
                foreach (Thing thing in neighbor.GetThingList(map))
                {
                    ThingDef? built = BuiltDef(thing);
                    if (built != null && built.HasSingleOrMultipleInteractionCells && ThingUtility.InteractionCellsWhenAt(built, thing.Position, thing.Rotation, map).Contains(position))
                        return thing;
                }
            }
            return null;
        }

        private static bool IsBuildingOrPlan(Thing thing)
        {
            return thing.def.category == ThingCategory.Building || thing.def.IsBlueprint || thing.def.IsFrame;
        }

        private static ThingDef? BuiltDef(Thing thing)
        {
            return thing.def.entityDefToBuild == null ? thing.def : thing.def.entityDefToBuild as ThingDef;
        }

        private static bool CanBeWalledIn(ThingDef built)
        {
            bool isWall = built.holdsRoof && built.passability == Traversability.Impassable;
            return !isWall && !built.IsDoor && !(built.building?.isNaturalRock ?? false);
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

        private static List<MaterialCount> RoomMaterials(Map map, ThingDef wallDef, ThingDef doorDef, ThingDef stuff, int wallCount, int doorCount)
        {
            IEnumerable<(ThingDef Material, int Count)> wallCosts = wallDef.CostListAdjusted(stuff).Select(cost => (cost.thingDef, cost.count * wallCount));
            IEnumerable<(ThingDef Material, int Count)> doorCosts = doorDef.CostListAdjusted(stuff).Select(cost => (cost.thingDef, cost.count * doorCount));
            return wallCosts.Concat(doorCosts)
                .GroupBy(cost => cost.Material)
                .Select(group => new MaterialCount(group.Key.label, group.Sum(cost => cost.Count), Buildables.CountOnMap(map, group.Key)))
                .Where(material => material.Needed > 0)
                .ToList();
        }

        private static Rot4 GameRotation(Facing facing)
        {
            switch (facing)
            {
                case Facing.North: return Rot4.North;
                case Facing.East: return Rot4.East;
                case Facing.South: return Rot4.South;
                case Facing.West: return Rot4.West;
                default: throw new ArgumentOutOfRangeException(nameof(facing), facing, "no rotation for this facing");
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
