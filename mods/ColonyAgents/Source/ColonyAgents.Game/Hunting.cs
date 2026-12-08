using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Hunting
    {
        public static ActionResult Mark(Map map, List<Pawn> colonists, HuntAnimals order)
        {
            if (map != Find.CurrentMap)
                return new Refused("the colony is not on the map in view, and only that map can be marked");
            List<Pawn> animals = WildAnimalsNearestFirst(map, OverseerFactsReader.Center(colonists));
            List<WildAnimal> facts = animals
                .Select(animal => new WildAnimal(animal.KindLabel, animal.Position.x, animal.Position.z, map.designationManager.DesignationOn(animal, DesignationDefOf.Hunt) != null))
                .ToList();
            AnimalPick pick = MarkRules.PickToHunt(order, facts);
            if (pick is NoAnimalPicked nothing)
                return new Refused(nothing.Refusal);
            var picked = (AnimalsPicked)pick;
            var designator = new Designator_Hunt();
            List<int> allowed = picked.Indexes.Where(each => designator.CanDesignateThing(animals[each]).Accepted).ToList();
            if (allowed.Count == 0)
            {
                WildAnimal first = facts[picked.Indexes[0]];
                return new Refused("the game does not allow hunting the " + first.Kind + " at (" + first.X + "," + first.Z + ")");
            }
            foreach (int each in allowed)
                designator.DesignateThing(animals[each]);
            return new Done(MarkRules.HuntMarked(allowed.Select(each => facts[each]).ToList(), picked.Note, MarkRules.WhyNobodyHunts(Hunters(colonists))));
        }

        private static List<Pawn> WildAnimalsNearestFirst(Map map, IntVec3 center)
        {
            return map.mapPawns.AllPawnsSpawned
                .Where(animal => animal.IsAnimal && animal.Faction == null && !animal.Dead && !animal.Position.Fogged(map))
                .OrderBy(animal => animal.Position.DistanceToSquared(center))
                .ToList();
        }

        private static IReadOnlyList<Hunter> Hunters(List<Pawn> colonists)
        {
            return colonists.Select(colonist => new Hunter(
                colonist.Name.ToStringShort,
                HuntingOn: colonist.workSettings?.WorkIsActive(WorkTypeDefOf.Hunting) ?? false,
                CannotHunt: colonist.WorkTypeIsDisabled(WorkTypeDefOf.Hunting),
                HasHuntingWeapon: colonist.equipment != null && WorkGiver_HunterHunt.HasHuntingWeapon(colonist)))
                .ToList();
        }
    }
}
