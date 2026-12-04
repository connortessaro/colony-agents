using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ColonyAgents.Game
{
    public static class SightReader
    {
        public const float SightRadiusInCells = 12f;
        private const int MostThingsListed = 30;

        public static IReadOnlyList<SightedThing> InSight(Pawn pawn)
        {
            Map? map = pawn.MapHeld;
            if (map == null)
                return Array.Empty<SightedThing>();
            return GenRadial.RadialDistinctThingsAround(pawn.Position, map, SightRadiusInCells, true)
                .Where(thing => thing != pawn)
                .Select(thing => (thing, kind: KindOf(thing)))
                .Where(entry => entry.kind != null)
                .Where(entry => GenSight.LineOfSight(pawn.Position, entry.thing.Position, map, true))
                .OrderBy(entry => ListingRank(entry.kind!))
                .Take(MostThingsListed)
                .Select(entry => new SightedThing(entry.kind!, entry.thing.LabelNoCount.CapitalizeFirst(), entry.thing.stackCount, entry.thing.Position.x, entry.thing.Position.z))
                .ToList();
        }

        private static int ListingRank(string kind)
        {
            switch (kind)
            {
                case "building": return 2;
                case "tree": return 2;
                case "item": return 1;
                default: return 0;
            }
        }

        private static string? KindOf(Thing thing)
        {
            if (thing is Pawn other)
            {
                if (other.IsColonist) return "colonist";
                if (other.HostileTo(Faction.OfPlayer)) return "hostile";
                if (other.IsPrisonerOfColony) return "prisoner";
                return other.RaceProps.Animal ? "animal" : "visitor";
            }
            switch (thing.def.category)
            {
                case ThingCategory.Item: return "item";
                case ThingCategory.Building: return thing.def.building != null && thing.def.building.isNaturalRock ? null : "building";
                case ThingCategory.Plant: return thing.def.plant != null && thing.def.plant.IsTree ? "tree" : null;
                default: return null;
            }
        }
    }
}
