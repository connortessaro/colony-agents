using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Animals
    {
        private const string NotInView = "the colony is not on the map in view, and only that map can be marked";

        public static AnimalFacts Read(Map map, IntVec3 center)
        {
            return new AnimalFacts(
                map.mapPawns.SpawnedColonyAnimals.Select(animal => Owned(map, animal)).ToList(),
                OthersNearestFirst(map, center).Select(animal => Other(map, animal)).ToList(),
                Pens(map))
            {
                Hay = CountOnMap(map, ThingDefOf.Hay),
                Kibble = CountOnMap(map, ThingDefOf.Kibble),
            };
        }

        public static ActionResult Tame(Map map, List<Pawn> colonists, TameAnimal order)
        {
            if (map != Find.CurrentMap)
                return new Refused(NotInView);
            List<Pawn> animals = OthersNearestFirst(map, OverseerFactsReader.Center(colonists));
            List<OtherAnimal> others = animals.Select(animal => Other(map, animal)).ToList();
            if (!AnimalRules.TryPickToTame(order.Target, others, out int index, out string noAnimal))
                return new Refused(noAnimal);
            OtherAnimal picked = others[index];
            string? whyNot = AnimalRules.WhyNotTame(picked) ?? AnimalRules.WhyNotTamer(picked, Handlers(colonists));
            if (whyNot != null)
                return new Refused(whyNot);
            var designator = new Designator_Tame();
            AcceptanceReport gameCheck = designator.CanDesignateThing(animals[index]);
            if (!gameCheck.Accepted)
                return new Refused(GameRefusal("taming the " + picked.Kind, gameCheck));
            designator.DesignateThing(animals[index]);
            return AnimalRules.MarkedToTame(picked);
        }

        public static ActionResult Slaughter(Map map, List<Pawn> colonists, SlaughterAnimals order)
        {
            if (map != Find.CurrentMap)
                return new Refused(NotInView);
            List<Pawn> owned = map.mapPawns.SpawnedColonyAnimals.ToList();
            List<ColonyAnimal> ownedFacts = owned.Select(animal => Owned(map, animal)).ToList();
            AnimalPick pick = AnimalRules.PickToSlaughter(order.Label, order.Count, ownedFacts, OtherFacts(map, colonists));
            if (pick is NoAnimalPicked nothing)
                return new Refused(nothing.Refusal);
            string? noHandler = AnimalRules.WhyNoHandler(Handlers(colonists));
            if (noHandler != null)
                return new Refused(noHandler);
            var picked = (AnimalsPicked)pick;
            var designator = new Designator_Slaughter();
            List<int> allowed = picked.Indexes.Where(each => designator.CanDesignateThing(owned[each]).Accepted).ToList();
            if (allowed.Count == 0)
                return new Refused("the game does not allow slaughtering " + ownedFacts[picked.Indexes[0]].Called + " now; an animal in a rage cannot be marked");
            foreach (int each in allowed)
                designator.DesignateThing(owned[each]);
            return AnimalRules.MarkedToSlaughter(allowed.Select(each => ownedFacts[each]).ToList(), picked.Note);
        }

        public static ActionResult Release(Map map, List<Pawn> colonists, ReleaseAnimal order)
        {
            if (map != Find.CurrentMap)
                return new Refused(NotInView);
            List<Pawn> owned = map.mapPawns.SpawnedColonyAnimals.ToList();
            List<ColonyAnimal> ownedFacts = owned.Select(animal => Owned(map, animal)).ToList();
            AnimalPick pick = AnimalRules.PickToRelease(order.Label, ownedFacts, OtherFacts(map, colonists));
            if (pick is NoAnimalPicked nothing)
                return new Refused(nothing.Refusal);
            string? noHandler = AnimalRules.WhyNoHandler(Handlers(colonists));
            if (noHandler != null)
                return new Refused(noHandler);
            int index = ((AnimalsPicked)pick).Indexes[0];
            var designator = new Designator_ReleaseAnimalToWild();
            AcceptanceReport gameCheck = designator.CanDesignateThing(owned[index]);
            if (!gameCheck.Accepted)
                return new Refused(GameRefusal("releasing " + ownedFacts[index].Called, gameCheck));
            designator.DesignateThing(owned[index]);
            return AnimalRules.MarkedToRelease(ownedFacts[index]);
        }

        private static List<OtherAnimal> OtherFacts(Map map, List<Pawn> colonists)
        {
            return OthersNearestFirst(map, OverseerFactsReader.Center(colonists)).Select(animal => Other(map, animal)).ToList();
        }

        private static List<Pawn> OthersNearestFirst(Map map, IntVec3 center)
        {
            return map.mapPawns.AllPawnsSpawned
                .Where(animal => animal.IsAnimal && animal.Faction != Faction.OfPlayer && !animal.Dead && !animal.Position.Fogged(map))
                .OrderBy(animal => animal.Position.DistanceToSquared(center))
                .ToList();
        }

        private static IReadOnlyList<Handler> Handlers(List<Pawn> colonists)
        {
            return colonists.Select(colonist => new Handler(colonist.Name.ToStringShort, colonist.skills?.GetSkill(SkillDefOf.Animals)?.Level ?? 0)
            {
                HandlingOn = colonist.workSettings?.WorkIsActive(WorkTypeDefOf.Handling) ?? false,
                CannotDoHandling = colonist.WorkTypeIsDisabled(WorkTypeDefOf.Handling),
            }).ToList();
        }

        private static ColonyAnimal Owned(Map map, Pawn animal)
        {
            string name = animal.Name != null && !animal.Name.Numerical ? animal.Name.ToStringShort : "";
            TrainableDef? haul = DefDatabase<TrainableDef>.GetNamedSilentFail("Haul");
            Need_Food? food = animal.needs?.food;
            return new ColonyAnimal(name, animal.KindLabel, animal.Position.x, animal.Position.z)
            {
                Grazes = animal.RaceProps.Eats(FoodTypeFlags.Plant),
                NeedsPen = AnimalPenUtility.NeedsToBeManagedByRope(animal),
                InPen = AnimalPenUtility.GetCurrentPenOf(animal, allowUnenclosedPens: false) != null,
                Hungry = food != null && food.CurCategory >= HungerCategory.Hungry,
                Wounded = animal.Downed || animal.health.hediffSet.hediffs.Any(hediff => hediff is Hediff_Injury),
                Hauls = haul != null && animal.training != null && animal.training.HasLearned(haul),
                Fights = animal.training != null && animal.training.HasLearned(TrainableDefOf.Release),
                MarkedToSlaughter = map.designationManager.DesignationOn(animal, DesignationDefOf.Slaughter) != null,
                MarkedToRelease = map.designationManager.DesignationOn(animal, DesignationDefOf.ReleaseAnimalToWild) != null,
                CanBeReleased = animal.RaceProps.canReleaseToWild,
                BondedTo = animal.relations?.GetFirstDirectRelationPawn(PawnRelationDefOf.Bond)?.LabelShort ?? "",
            };
        }

        private static OtherAnimal Other(Map map, Pawn animal)
        {
            return new OtherAnimal(animal.KindLabel, animal.Position.x, animal.Position.z)
            {
                Faction = animal.Faction?.Name ?? "",
                Wildness = animal.GetStatValue(StatDefOf.Wildness),
                Scaria = animal.health.hediffSet.HasHediff(HediffDefOf.Scaria),
                Manhunter = animal.InAggroMentalState,
                ManhunterChance = PawnUtility.GetManhunterOnTameFailChance(animal),
                SkillNeeded = TrainableUtility.MinimumHandlingSkill(animal),
                MarkedToTame = map.designationManager.DesignationOn(animal, DesignationDefOf.Tame) != null,
                GoodFor = GoodFor(animal.def),
            };
        }

        private static List<string> GoodFor(ThingDef race)
        {
            var uses = new List<string>();
            if (race.GetCompProperties<CompProperties_Milkable>()?.milkDef is ThingDef milk)
                uses.Add(milk.label);
            if (race.GetCompProperties<CompProperties_Shearable>()?.woolDef is ThingDef wool)
                uses.Add(wool.label);
            if (race.GetCompProperties<CompProperties_EggLayer>() != null)
                uses.Add("eggs");
            TrainableDef? haul = DefDatabase<TrainableDef>.GetNamedSilentFail("Haul");
            if (haul != null && Pawn_TrainingTracker.CanAssignToTrain(haul, race, out _).Accepted)
                uses.Add("hauling");
            if (Pawn_TrainingTracker.CanAssignToTrain(TrainableDefOf.Release, race, out _).Accepted)
                uses.Add("fighting");
            if (race.race.packAnimal)
                uses.Add("carrying caravan packs");
            return uses;
        }

        private static List<PenReading> Pens(Map map)
        {
            return map.listerBuildings.allBuildingsAnimalPenMarkers
                .Select(marker => (Marker: marker, Comp: marker.TryGetComp<CompAnimalPenMarker>()))
                .Where(pen => pen.Comp != null)
                .Select(pen => new PenReading(pen.Comp.label, pen.Marker.Position.x, pen.Marker.Position.z, pen.Comp.PenState.Enclosed))
                .ToList();
        }

        private static int CountOnMap(Map map, ThingDef def)
        {
            return map.listerThings.ThingsOfDef(def).Where(thing => !thing.IsForbidden(Faction.OfPlayer)).Sum(thing => thing.stackCount);
        }

        private static string GameRefusal(string doing, AcceptanceReport check)
        {
            return "the game does not allow " + doing + (check.Reason.NullOrEmpty() ? "" : ": " + check.Reason.TrimEnd('.'));
        }
    }
}
