using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class DoorsOnMap
    {
        public static BlockedDoor? FirstBlocked(Map map, IReadOnlyCollection<MapCell> wallsToPlace, IReadOnlyCollection<MapCell> doorsToPlace)
        {
            return DoorRules.FirstBlocked(wallsToPlace, doorsToPlace, cell => HasDoor(map, cell), cell => Blocked(map, cell));
        }

        private static bool HasDoor(Map map, MapCell cell)
        {
            var position = new IntVec3(cell.X, 0, cell.Z);
            return position.InBounds(map) && position.GetThingList(map).Any(thing => StandsOrIsPlanned(thing)?.IsDoor == true);
        }

        private static bool Blocked(Map map, MapCell cell)
        {
            var position = new IntVec3(cell.X, 0, cell.Z);
            if (!position.InBounds(map) || !position.Walkable(map))
                return true;
            return position.GetThingList(map).Any(thing => StandsOrIsPlanned(thing)?.passability == Traversability.Impassable);
        }

        private static ThingDef? StandsOrIsPlanned(Thing thing)
        {
            if (thing.def.entityDefToBuild == null)
                return thing.def;
            return thing.Faction == Faction.OfPlayer ? thing.def.entityDefToBuild as ThingDef : null;
        }
    }
}
