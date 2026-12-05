using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum PrisonerInteraction { Keep, ReduceResistance, Recruit, Release }

    public sealed record OverseenPrisoner(string Name, string Kind, string Faction, string Interaction)
    {
        public float? Resistance { get; init; }
        public bool Recruitable { get; init; } = true;
        public bool InPrisonRoom { get; init; }
        public bool Escaping { get; init; }
        public bool Downed { get; init; }
        public BedKind Bed { get; init; }
        public IReadOnlyList<CareCondition> Conditions { get; init; } = Array.Empty<CareCondition>();
        public int? HoursUntilBleedingOut { get; init; }
        public IReadOnlyList<SkillReading> Skills { get; init; } = Array.Empty<SkillReading>();
    }

    public sealed record CaptureCandidate(string Name, string Kind, string Faction, int X, int Z)
    {
        public bool Hostile { get; init; }
        public bool Downed { get; init; }
        public bool CanBeCaptured { get; init; } = true;
        public bool IsPrisoner { get; init; }
        public bool AngersFaction { get; init; }
        public bool Recruitable { get; init; } = true;
        public int? HoursUntilBleedingOut { get; init; }
        public IReadOnlyList<SkillReading> Skills { get; init; } = Array.Empty<SkillReading>();
    }

    public sealed record CaptorFacts(string Name, int CellsAway)
    {
        public string WhyNotAble { get; init; } = "";
        public bool CanReach { get; init; }
    }

    public sealed record PrisonBedReading(int X, int Z, string Owner);

    public sealed record PrisonFacts(IReadOnlyList<OverseenPrisoner> Prisoners, IReadOnlyList<CaptureCandidate> DownedHostiles, IReadOnlyList<PrisonBedReading> Beds)
    {
        public static readonly PrisonFacts None = new PrisonFacts(Array.Empty<OverseenPrisoner>(), Array.Empty<CaptureCandidate>(), Array.Empty<PrisonBedReading>());
    }

    public static class PrisonRules
    {
        public const string HowToMakeAPrisonBed = "build a bed inside a closed room with a door, then mark it with prison_bed <x> <z> prisoners";

        private static readonly Dictionary<string, PrisonerInteraction> InteractionsByWord = new Dictionary<string, PrisonerInteraction>
        {
            ["keep"] = PrisonerInteraction.Keep,
            ["reduce_resistance"] = PrisonerInteraction.ReduceResistance,
            ["recruit"] = PrisonerInteraction.Recruit,
            ["release"] = PrisonerInteraction.Release,
        };

        private const string NeverExecute = "the overseer never executes prisoners: execution kills the prisoner and upsets the colonists; keep or release a prisoner instead";
        private const string NeverHarvest = "the overseer never harvests a prisoner's organs: it kills or maims them and upsets the colonists; keep or release a prisoner instead";

        private static readonly Dictionary<string, string> InteractionsNotOffered = new Dictionary<string, string>
        {
            ["execute"] = NeverExecute,
            ["execution"] = NeverExecute,
            ["kill"] = NeverExecute,
            ["harvest"] = NeverHarvest,
            ["harvest_organs"] = NeverHarvest,
            ["organ_harvest"] = NeverHarvest,
            ["enslave"] = NeedsExpansion("enslave", "Ideology"),
            ["reduce_will"] = NeedsExpansion("reduce_will", "Ideology"),
            ["convert"] = NeedsExpansion("convert", "Ideology"),
            ["bloodfeed"] = NeedsExpansion("bloodfeed", "Biotech"),
            ["hemogen_farm"] = NeedsExpansion("hemogen_farm", "Biotech"),
            ["study"] = NeedsExpansion("study", "Anomaly"),
            ["interrogate"] = NeedsExpansion("interrogate", "Anomaly"),
        };

        private static string NeedsExpansion(string interaction, string expansion)
        {
            return interaction + " needs the " + expansion + " expansion, which is not loaded";
        }

        public static string Word(PrisonerInteraction interaction)
        {
            return InteractionsByWord.First(pair => pair.Value == interaction).Key;
        }

        public static string InteractionWords => string.Join(", ", InteractionsByWord.Keys);

        public static bool TryReadInteraction(string asked, out PrisonerInteraction interaction, out string whyNot)
        {
            string word = asked.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
            whyNot = "";
            if (InteractionsByWord.TryGetValue(word, out interaction))
                return true;
            whyNot = InteractionsNotOffered.TryGetValue(word, out string? cause)
                ? cause
                : "interaction must be one of " + InteractionWords;
            return false;
        }

        public static bool ShownForCapture(CaptureCandidate candidate)
        {
            return candidate.Hostile && candidate.Downed && candidate.CanBeCaptured && !candidate.IsPrisoner;
        }

        public static bool IsWarden(IReadOnlyList<WorkPriorityReading> work)
        {
            return work.Any(each => each.WorkType == "Warden" && !each.CannotDo && each.Priority > 0);
        }

        public static bool TryPickTarget(PawnTarget target, IReadOnlyList<CaptureCandidate> candidates, out int index, out string refusal)
        {
            refusal = "";
            index = target switch
            {
                PawnAtCell cell => IndexOf(candidates, candidate => candidate.X == cell.X && candidate.Z == cell.Z),
                PawnNamed named => FirstNamed(named.Label, candidates),
                _ => -1,
            };
            if (index >= 0)
                return true;
            string nobody = target is PawnAtCell at ? "nobody who can be captured lies at (" + at.X + "," + at.Z + ")" : "nobody named " + target.Words + " is on the map";
            List<string> downed = candidates.Where(ShownForCapture).Select(candidate => candidate.Name + " at " + Cell(candidate.X, candidate.Z)).ToList();
            refusal = nobody + ". Downed hostiles: " + (downed.Count == 0 ? "none" : string.Join(", ", downed));
            return false;
        }

        private static int FirstNamed(string label, IReadOnlyList<CaptureCandidate> candidates)
        {
            Func<CaptureCandidate, bool>[] bestFirst =
            {
                candidate => candidate.Downed && NameMatching.Same(label, candidate.Name),
                candidate => NameMatching.Same(label, candidate.Name),
                candidate => candidate.Downed && NameMatching.Same(label, candidate.Kind),
                candidate => NameMatching.Same(label, candidate.Kind),
            };
            foreach (Func<CaptureCandidate, bool> matches in bestFirst)
            {
                int index = IndexOf(candidates, matches);
                if (index >= 0)
                    return index;
            }
            return -1;
        }

        private static int IndexOf<T>(IReadOnlyList<T> items, Func<T, bool> matches)
        {
            for (int index = 0; index < items.Count; index++)
                if (matches(items[index]))
                    return index;
            return -1;
        }

        public static string? WhyNotCapture(CaptureCandidate candidate, string angerFactionAsked)
        {
            if (candidate.IsPrisoner)
                return candidate.Name + " is already a prisoner of the colony";
            if (!candidate.Downed)
                return candidate.Name + " is not downed; only a downed pawn can be captured";
            if (!candidate.CanBeCaptured)
                return candidate.Name + " cannot be captured";
            if (candidate.AngersFaction && !NameMatching.Same(angerFactionAsked, candidate.Faction))
                return "capturing " + candidate.Name + " angers " + candidate.Faction + ", which is not hostile to the colony; to do it anyway, call capture again with anger_faction set to " + candidate.Faction;
            return null;
        }

        public static bool TryPickCaptor(string asked, IReadOnlyList<CaptorFacts> captors, string targetName, out int index, out string refusal)
        {
            refusal = "";
            if (asked.Length > 0)
            {
                index = IndexOf(captors, captor => NameMatching.Same(asked, captor.Name));
                if (index < 0)
                    refusal = "there is no colonist named " + asked + ". Colonists: " + string.Join(", ", captors.Select(captor => captor.Name));
                else if (captors[index].WhyNotAble.Length > 0)
                    refusal = captors[index].Name + " " + captors[index].WhyNotAble;
                else if (!captors[index].CanReach)
                    refusal = captors[index].Name + " cannot reach " + targetName;
                return refusal.Length == 0;
            }
            index = -1;
            for (int each = 0; each < captors.Count; each++)
                if (captors[each].WhyNotAble.Length == 0 && captors[each].CanReach && (index < 0 || captors[each].CellsAway < captors[index].CellsAway))
                    index = each;
            if (index >= 0)
                return true;
            List<string> reasons = captors.Select(captor => captor.Name + " " + (captor.WhyNotAble.Length > 0 ? captor.WhyNotAble : "cannot reach " + targetName)).ToList();
            refusal = "no colonist can reach " + targetName + ": " + string.Join("; ", reasons);
            return false;
        }

        public static string NoPrisonerBed(string name)
        {
            return "there is no free prisoner bed for " + name + "; " + HowToMakeAPrisonBed;
        }

        public static Done CaptureStarted(string captor, CaptureCandidate candidate, int bedX, int bedZ)
        {
            string description = captor + " goes to capture " + candidate.Name + " of " + candidate.Faction + " at " + Cell(candidate.X, candidate.Z) + " and carry them to the prison bed at " + Cell(bedX, bedZ);
            if (candidate.AngersFaction)
                description += "; this angers " + candidate.Faction;
            if (!candidate.Recruitable)
                description += "; " + candidate.Name + " can never be recruited";
            return new Done(description);
        }

        public static bool TryPickPrisoner(string asked, IReadOnlyList<OverseenPrisoner> prisoners, out int index, out string refusal)
        {
            refusal = "";
            index = IndexOf(prisoners, prisoner => NameMatching.Same(asked, prisoner.Name));
            if (index >= 0)
                return true;
            refusal = prisoners.Count == 0
                ? "the colony holds no prisoners"
                : "there is no prisoner named " + asked + ". Prisoners: " + string.Join(", ", prisoners.Select(prisoner => prisoner.Name));
            return false;
        }

        public static ActionResult SetInteraction(OverseenPrisoner prisoner, PrisonerInteraction asked, bool anyWarden)
        {
            bool recruiting = asked == PrisonerInteraction.Recruit || asked == PrisonerInteraction.ReduceResistance;
            if (recruiting && !prisoner.Recruitable)
                return new Refused(prisoner.Name + " is unrecruitable; keep or release them");
            if (asked == PrisonerInteraction.ReduceResistance && prisoner.Resistance is float resistance && resistance <= 0)
                return new Refused(prisoner.Name + " has no resistance left; set recruit instead");
            string description = prisoner.Interaction == Word(asked)
                ? prisoner.Name + "'s interaction is already " + Word(asked)
                : prisoner.Name + "'s interaction is now " + Word(asked);
            if (!anyWarden)
                description += "; no colonist has Warden work, so nobody feeds or talks to prisoners until I give one Warden with set_work";
            return new Done(description);
        }

        public static Done BedMarked(string theBed, bool forPrisoners, IReadOnlyList<string> formerOwners, bool closedRoom)
        {
            string description = theBed + " is now for " + (forPrisoners ? "prisoners" : "colonists");
            if (formerOwners.Count > 0)
                description += "; " + string.Join(", ", formerOwners) + (formerOwners.Count == 1 ? " no longer owns it" : " no longer own it");
            if (forPrisoners && closedRoom)
                description += "; its room is a prison room, and a bed built there later is a prison bed by itself";
            if (forPrisoners && !closedRoom)
                description += "; its room is not closed, so a prisoner can walk away: wall it in with a door";
            return new Done(description);
        }

        public static string Cell(int x, int z)
        {
            return "(" + x + "," + z + ")";
        }
    }
}
