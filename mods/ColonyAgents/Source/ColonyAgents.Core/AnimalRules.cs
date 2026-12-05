using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record ColonyAnimal(string Name, string Kind, int X, int Z)
    {
        public bool Grazes { get; init; }
        public bool NeedsPen { get; init; }
        public bool InPen { get; init; }
        public bool Hungry { get; init; }
        public bool Wounded { get; init; }
        public bool Hauls { get; init; }
        public bool Fights { get; init; }
        public bool MarkedToSlaughter { get; init; }
        public bool MarkedToRelease { get; init; }
        public bool CanBeReleased { get; init; } = true;
        public string BondedTo { get; init; } = "";

        public string Called => Name.Length > 0 ? Name + " the " + Kind : "the " + Kind;
    }

    public sealed record OtherAnimal(string Kind, int X, int Z)
    {
        public string Faction { get; init; } = "";
        public float Wildness { get; init; }
        public bool Scaria { get; init; }
        public bool Manhunter { get; init; }
        public float ManhunterChance { get; init; }
        public int SkillNeeded { get; init; }
        public bool MarkedToTame { get; init; }
        public IReadOnlyList<string> GoodFor { get; init; } = Array.Empty<string>();
    }

    public sealed record PenReading(string Name, int X, int Z, bool Enclosed);

    public sealed record AnimalFacts(IReadOnlyList<ColonyAnimal> Owned, IReadOnlyList<OtherAnimal> Others, IReadOnlyList<PenReading> Pens)
    {
        public int Hay { get; init; }
        public int Kibble { get; init; }

        public static readonly AnimalFacts None = new AnimalFacts(Array.Empty<ColonyAnimal>(), Array.Empty<OtherAnimal>(), Array.Empty<PenReading>());
    }

    public sealed record Handler(string Name, int AnimalsSkill)
    {
        public bool HandlingOn { get; init; }
        public bool CannotDoHandling { get; init; }
    }

    public abstract record AnimalPick;

    public sealed record AnimalsPicked(IReadOnlyList<int> Indexes, string Note = "") : AnimalPick;

    public sealed record NoAnimalPicked(string Refusal) : AnimalPick;

    public static class AnimalRules
    {
        public const int TameSearchCells = 10;
        private const string HandlingWork = "Handling";
        private const string AnimalsSkill = "Animals";

        public static IReadOnlyList<Handler> Handlers(IReadOnlyList<OverseenColonist> colonists)
        {
            return colonists.Select(colonist =>
            {
                WorkPriorityReading? handling = colonist.Work.FirstOrDefault(work => work.WorkType == HandlingWork);
                int skill = colonist.Skills.FirstOrDefault(each => each.Name == AnimalsSkill)?.Level ?? 0;
                return new Handler(colonist.Name, skill)
                {
                    HandlingOn = handling != null && !handling.CannotDo && handling.Priority > 0,
                    CannotDoHandling = handling == null || handling.CannotDo,
                };
            }).ToList();
        }

        public static bool CanBeTamed(OtherAnimal animal)
        {
            return animal.Faction.Length == 0 && animal.Wildness < 1f && !animal.Scaria && !animal.Manhunter;
        }

        public static bool SameKind(string asked, string kind)
        {
            return NameMatching.Same(asked, kind) || NameMatching.Same(asked, kind + "s") || NameMatching.Same(asked, kind + "es");
        }

        public static bool TryPickToTame(PawnTarget target, IReadOnlyList<OtherAnimal> nearestFirst, out int index, out string refusal)
        {
            refusal = "";
            List<int> matching = target switch
            {
                PawnAtCell cell => Enumerable.Range(0, nearestFirst.Count)
                    .Where(each => CellsApart(nearestFirst[each], cell.X, cell.Z) <= TameSearchCells)
                    .OrderBy(each => CellsApart(nearestFirst[each], cell.X, cell.Z))
                    .ToList(),
                PawnNamed named => Enumerable.Range(0, nearestFirst.Count).Where(each => SameKind(named.Label, nearestFirst[each].Kind)).ToList(),
                _ => new List<int>(),
            };
            if (matching.Count > 0)
            {
                index = matching.FirstOrDefault(each => CanBeTamed(nearestFirst[each]) && !nearestFirst[each].MarkedToTame, matching[0]);
                return true;
            }
            index = -1;
            string nothing = target is PawnAtCell at
                ? "there is no animal within " + TameSearchCells + " cells of " + Cell(at.X, at.Z)
                : "there is no " + target.Words + " on the map";
            List<string> tameable = nearestFirst.Where(CanBeTamed).Select(animal => animal.Kind + " at " + Cell(animal.X, animal.Z)).Distinct().ToList();
            refusal = nothing + ". Animals I can tame: " + (tameable.Count == 0 ? "none" : string.Join(", ", tameable.Take(TameSearchCells)));
            return false;
        }

        public static string? WhyNotTame(OtherAnimal animal)
        {
            string what = "the " + animal.Kind + " at " + Cell(animal.X, animal.Z);
            if (animal.Faction.Length > 0)
                return what + " belongs to " + animal.Faction + "; only wild animals can be tamed";
            if (animal.Wildness >= 1f)
                return what + " is too wild to tame: wildness " + Percent(animal.Wildness);
            if (animal.Scaria)
                return what + " has scaria, which makes it too aggressive to tame";
            if (animal.Manhunter)
                return what + " is manhunter and attacks anyone near it; it cannot be tamed until it calms down";
            if (animal.MarkedToTame)
                return what + " is already marked to tame";
            return null;
        }

        public static string? WhyNoHandler(IReadOnlyList<Handler> handlers)
        {
            if (handlers.Any(handler => handler.HandlingOn))
                return null;
            List<Handler> able = handlers.Where(handler => !handler.CannotDoHandling).OrderByDescending(handler => handler.AnimalsSkill).ToList();
            if (able.Count == 0)
                return "nobody in the colony can do Handling work, and only handlers tame, rope, release and slaughter animals";
            return "nobody has Handling work, and only handlers tame, rope, release and slaughter animals; give it to "
                + string.Join(" or ", able.Take(2).Select(handler => handler.Name + " (Animals " + handler.AnimalsSkill + ")")) + " with set_work";
        }

        public static string? WhyNotTamer(OtherAnimal animal, IReadOnlyList<Handler> handlers)
        {
            string? noHandler = WhyNoHandler(handlers);
            if (noHandler != null)
                return noHandler;
            Handler best = handlers.Where(handler => handler.HandlingOn).OrderByDescending(handler => handler.AnimalsSkill).First();
            if (best.AnimalsSkill < animal.SkillNeeded)
                return "taming a " + animal.Kind + " needs Animals skill " + animal.SkillNeeded + ", and the best handler, " + best.Name + ", has " + best.AnimalsSkill;
            return null;
        }

        public static Done MarkedToTame(OtherAnimal animal)
        {
            string description = "marked the " + animal.Kind + " at " + Cell(animal.X, animal.Z) + " to tame as Handling work; a handler brings it food over several tries";
            if (animal.ManhunterChance > 0)
                description += "; each failed try has a " + Percent(animal.ManhunterChance) + " chance to turn it manhunter";
            return new Done(description);
        }

        public static AnimalPick PickToSlaughter(string asked, int count, IReadOnlyList<ColonyAnimal> owned, IReadOnlyList<OtherAnimal> others)
        {
            int named = IndexOfName(asked, owned);
            if (named >= 0)
                return owned[named].MarkedToSlaughter
                    ? new NoAnimalPicked(owned[named].Called + " is already marked to slaughter")
                    : new AnimalsPicked(new[] { named });
            List<int> ofKind = Enumerable.Range(0, owned.Count).Where(each => SameKind(asked, owned[each].Kind)).ToList();
            if (ofKind.Count == 0)
                return new NoAnimalPicked(NotTheColonys(asked, owned, others, "slaughtered; to kill a wild animal for meat, mark it with designate hunt"));
            List<int> unmarked = ofKind.Where(each => !owned[each].MarkedToSlaughter).ToList();
            if (unmarked.Count == 0)
                return new NoAnimalPicked("every " + owned[ofKind[0]].Kind + " of the colony is already marked to slaughter");
            List<int> bonded = unmarked.Where(each => owned[each].BondedTo.Length > 0).ToList();
            List<int> picked = unmarked.Where(each => owned[each].BondedTo.Length == 0)
                .OrderBy(each => owned[each].Hauls || owned[each].Fights)
                .Take(count)
                .ToList();
            string bondedText = string.Join(", ", bonded.Select(each => owned[each].Called + " is bonded to " + owned[each].BondedTo));
            if (picked.Count == 0)
                return new NoAnimalPicked("every unmarked " + owned[ofKind[0]].Kind + " is bonded, and slaughtering one breaks its colonist's heart: " + bondedText + "; name one to slaughter it anyway");
            var notes = new List<string>();
            if (picked.Count < count)
                notes.Add("only " + picked.Count + " of the " + count + " asked could be marked");
            if (bonded.Count > 0)
                notes.Add("skipped " + bondedText + "; name it to slaughter it anyway");
            return new AnimalsPicked(picked, string.Join("; ", notes));
        }

        public static Done MarkedToSlaughter(IReadOnlyList<ColonyAnimal> animals, string note)
        {
            string description = "marked " + string.Join(", ", animals.Select(animal => animal.Called + " at " + Cell(animal.X, animal.Z)))
                + " to slaughter as Handling work, for meat and leather";
            if (note.Length > 0)
                description += "; " + note;
            return new Done(description);
        }

        public static AnimalPick PickToRelease(string asked, IReadOnlyList<ColonyAnimal> owned, IReadOnlyList<OtherAnimal> others)
        {
            int named = IndexOfName(asked, owned);
            List<int> matching = named >= 0
                ? new List<int> { named }
                : Enumerable.Range(0, owned.Count).Where(each => SameKind(asked, owned[each].Kind)).ToList();
            if (matching.Count == 0)
                return new NoAnimalPicked(NotTheColonys(asked, owned, others, "released"));
            ColonyAnimal first = owned[matching[0]];
            if (!first.CanBeReleased)
                return new NoAnimalPicked("a " + first.Kind + " cannot be released to the wild");
            int unmarked = matching.FirstOrDefault(each => !owned[each].MarkedToRelease, -1);
            if (unmarked < 0)
                return new NoAnimalPicked(named >= 0 ? first.Called + " is already marked to release" : "every " + first.Kind + " of the colony is already marked to release");
            return new AnimalsPicked(new[] { unmarked });
        }

        public static Done MarkedToRelease(ColonyAnimal animal)
        {
            string description = "marked " + animal.Called + " at " + Cell(animal.X, animal.Z) + " to release to the wild as Handling work";
            if (animal.BondedTo.Length > 0)
                description += "; it is bonded to " + animal.BondedTo + ", who will miss it";
            return new Done(description);
        }

        private static string NotTheColonys(string asked, IReadOnlyList<ColonyAnimal> owned, IReadOnlyList<OtherAnimal> others, string onlyOwnCan)
        {
            OtherAnimal? other = others.FirstOrDefault(animal => SameKind(asked, animal.Kind));
            if (other != null)
                return "the " + other.Kind + " at " + Cell(other.X, other.Z) + " is not the colony's animal; only the colony's own animals can be " + onlyOwnCan;
            return "the colony has no animal called " + asked + ". Colony animals: " + (owned.Count == 0 ? "none" : AnimalText.KindsWithNames(owned));
        }

        private static int IndexOfName(string asked, IReadOnlyList<ColonyAnimal> owned)
        {
            for (int index = 0; index < owned.Count; index++)
                if (owned[index].Name.Length > 0 && NameMatching.Same(asked, owned[index].Name))
                    return index;
            return -1;
        }

        private static int CellsApart(OtherAnimal animal, int x, int z)
        {
            return Math.Max(Math.Abs(animal.X - x), Math.Abs(animal.Z - z));
        }

        public static string Percent(float fraction)
        {
            return ((int)Math.Round(fraction * 100)).ToString(CultureInfo.InvariantCulture) + "%";
        }

        public static string Cell(int x, int z)
        {
            return "(" + x + "," + z + ")";
        }
    }
}
