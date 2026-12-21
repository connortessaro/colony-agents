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
                .Select(entry => Sighted(entry.thing, entry.kind!))
                .ToList();
        }

        private static SightedThing Sighted(Thing thing, string kind)
        {
            var sighted = new SightedThing(kind, thing.LabelNoCount.CapitalizeFirst(), thing.stackCount, thing.Position.x, thing.Position.z)
            {
                StoneChunk = thing.def.IsWithinCategory(ThingCategoryDefOf.StoneChunks),
                IsWeapon = thing.def.IsWeapon,
                IsApparel = thing.def.IsApparel,
                InStorage = StoreUtility.CurrentStoragePriorityOf(thing, true) > StoragePriority.Unstored,
            };
            if (kind == "colonist" && thing is Pawn colonist)
                return sighted with { Job = ColonistReader.JobReport(colonist), Wounds = BodyReader.VisibleWounds(colonist) };
            return sighted;
        }

        private static string? KindOf(Thing thing)
        {
            if (thing is Fire fire)
                return fire.parent == null ? "fire" : null;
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
