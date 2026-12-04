using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class PowerLines
    {
        public static IReadOnlyList<PowerNetReading> Nets(Map map)
        {
            return map.powerNetManager.AllNetsListForReading
                .Where(net => net.powerComps.Count > 0 || net.batteryComps.Count > 0)
                .Select(Read)
                .ToList();
        }

        public static IReadOnlyList<UnpoweredBuilding> Unpowered(Map map)
        {
            return map.listerBuildings.allBuildingsColonist
                .Where(building => building.PowerComp is CompPowerTrader trader && trader.PowerNet == null && !building.def.EverTransmitsPower && !building.Position.Fogged(map))
                .Select(building => new UnpoweredBuilding(building.def.label, building.Position.x, building.Position.z))
                .ToList();
        }

        public static ActionResult Connect(Map map, ConnectPower order)
        {
            if (map != Find.CurrentMap)
                return new Refused("the colony is not on the map in view, and only that map can be built on");
            var cell = new IntVec3(order.CellX, 0, order.CellZ);
            string where = "(" + order.CellX + "," + order.CellZ + ")";
            if (!cell.InBounds(map))
                return new Refused(where + " is outside the map");
            if (cell.Fogged(map))
                return new Refused(where + " is still unexplored");

            List<ThingDef> conduits = Buildables.AllDefs().Where(IsConduit).OrderBy(def => def.CostList?.Sum(cost => cost.count) ?? 0).ToList();
            ThingDef? conduit = conduits.FirstOrDefault(def => Buildables.Lock(def, map) == null);
            if (conduit == null)
                return new Refused(conduits.Count == 0 ? "the game knows no power conduit" : BuildCatalog.LockRefusal(conduits[0].label, Buildables.Lock(conduits[0], map)!));

            Thing? targetThing = PoweredThingAt(map, cell);
            ThingDef? targetDef = targetThing == null ? null : BuiltDef(targetThing);
            var target = new PowerTarget(targetDef?.label ?? "", order.CellX, order.CellZ);
            PowerNet? targetNet = (targetThing as Building)?.PowerComp?.PowerNet;
            if (targetNet != null && targetNet.hasPowerSource)
                return new Done(PowerRules.AlreadyPowered(target));

            HashSet<(int X, int Z)> starts = GeneratorCells(map, targetThing);
            if (starts.Count == 0)
                return new Refused(PowerRules.NothingToConnectFrom(target));
            IReadOnlySet<(int X, int Z)> ends;
            if (targetNet != null)
                ends = targetNet.transmitters.SelectMany(transmitter => Cells(transmitter.parent)).ToHashSet();
            else if (targetThing != null && targetDef!.EverTransmitsPower)
                ends = Cells(targetThing).ToHashSet();
            else
                ends = ConduitRoutes.WithinReach(targetThing?.Position.x ?? cell.x, targetThing?.Position.z ?? cell.z);

            var designator = new Designator_Build(conduit);
            PowerRoute route = ConduitRoutes.Find(new RouteAsk(starts, ends, CarryingCells(map), each => CanLay(map, designator, each)));
            if (route is NoRoute)
                return new Refused(PowerRules.NoPath(target));
            if (route is RouteTooLong)
                return new Refused(PowerRules.TooLong(target));
            IReadOnlyList<(int X, int Z)> newConduits = ((RouteFound)route).NewConduits;

            List<MaterialCount> eachConduit = Buildables.Read(conduit, map, new Dictionary<ThingDef, int>()).Choices[0].Materials.ToList();
            List<Pawn> builders = map.mapPawns.FreeColonistsSpawned.Where(each => !each.WorkTypeIsDisabled(WorkTypeDefOf.Construction)).ToList();
            var facts = new ConnectFacts(
                Target: target,
                ConduitLabel: conduit.label,
                NewConduits: newConduits,
                NobodyCanConstruct: builders.Count == 0,
                NobodyHasConstructionOn: !builders.Any(each => each.workSettings?.WorkIsActive(WorkTypeDefOf.Construction) ?? false),
                Materials: eachConduit.Select(material => material with { Needed = material.Needed * newConduits.Count }).ToList());
            string? refusal = PowerRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);
            foreach ((int x, int z) in newConduits)
                designator.DesignateSingleCell(new IntVec3(x, 0, z));
            return new Done(PowerRules.Placed(facts));
        }

        private static PowerNetReading Read(PowerNet net)
        {
            List<CompPowerTrader> generators = net.powerComps.Where(comp => comp is CompPowerPlant).ToList();
            List<CompPowerTrader> users = net.powerComps.Where(comp => !(comp is CompPowerPlant)).ToList();
            IntVec3 cell = generators.Count > 0 ? generators[0].parent.Position : net.transmitters[0].parent.Position;
            return new PowerNetReading(
                X: cell.x,
                Z: cell.z,
                Generators: generators.Count,
                ProducedWatts: (int)generators.Where(comp => comp.PowerOutput > 0f).Sum(comp => comp.PowerOutput),
                NeededWatts: (int)users.Where(comp => comp.PowerOutput < 0f && FlickUtility.WantsToBeOn(comp.parent)).Sum(comp => -comp.PowerOutput),
                Batteries: net.batteryComps.Count,
                StoredWattDays: (int)net.batteryComps.Sum(battery => battery.StoredEnergy),
                CapacityWattDays: (int)net.batteryComps.Sum(battery => battery.Props.storedEnergyMax),
                Users: users.Count);
        }

        private static bool IsConduit(ThingDef def)
        {
            return def.EverTransmitsPower && def.building != null && !def.building.isEdifice && def.size == IntVec2.One;
        }

        private static ThingDef? BuiltDef(Thing thing)
        {
            return thing.def.entityDefToBuild != null ? thing.def.entityDefToBuild as ThingDef : thing.def;
        }

        private static Thing? PoweredThingAt(Map map, IntVec3 cell)
        {
            return cell.GetThingList(map)
                .Where(thing => thing.Faction == Faction.OfPlayer && BuiltDef(thing) is ThingDef def && (def.ConnectToPower || def.EverTransmitsPower))
                .OrderBy(thing => IsConduit(BuiltDef(thing)!))
                .FirstOrDefault();
        }

        private static HashSet<(int X, int Z)> GeneratorCells(Map map, Thing? target)
        {
            var cells = new HashSet<(int X, int Z)>();
            foreach (PowerNet net in map.powerNetManager.AllNetsListForReading.Where(net => net.hasPowerSource))
                foreach (CompPower transmitter in net.transmitters.Where(transmitter => transmitter.parent != target))
                    cells.UnionWith(Cells(transmitter.parent));
            foreach (Thing planned in Planned(map).Where(thing => thing != target && IsGenerator(BuiltDef(thing)!)))
                cells.UnionWith(Cells(planned));
            return cells;
        }

        private static HashSet<(int X, int Z)> CarryingCells(Map map)
        {
            var cells = new HashSet<(int X, int Z)>();
            foreach (PowerNet net in map.powerNetManager.AllNetsListForReading)
                foreach (CompPower transmitter in net.transmitters)
                    cells.UnionWith(Cells(transmitter.parent));
            foreach (Thing planned in Planned(map).Where(thing => BuiltDef(thing)!.EverTransmitsPower))
                cells.UnionWith(Cells(planned));
            return cells;
        }

        private static IEnumerable<Thing> Planned(Map map)
        {
            return map.listerThings.ThingsInGroup(ThingRequestGroup.Blueprint)
                .Concat(map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingFrame))
                .Where(thing => thing.Faction == Faction.OfPlayer && thing.def.entityDefToBuild is ThingDef);
        }

        private static bool IsGenerator(ThingDef def)
        {
            return def.comps.Any(comp => comp is CompProperties_Power power && power.compClass != null && typeof(CompPowerPlant).IsAssignableFrom(power.compClass));
        }

        private static IEnumerable<(int X, int Z)> Cells(Thing thing)
        {
            return thing.OccupiedRect().Cells.Select(each => (each.x, each.z));
        }

        private static bool CanLay(Map map, Designator_Build designator, (int X, int Z) cell)
        {
            var position = new IntVec3(cell.X, 0, cell.Z);
            return position.InBounds(map) && !position.Fogged(map) && designator.CanDesignateCell(position).Accepted;
        }
    }
}
