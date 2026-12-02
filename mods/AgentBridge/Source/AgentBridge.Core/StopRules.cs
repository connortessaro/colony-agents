using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public sealed class StopKind
    {
        public StopKind(string name, string description, int everyTicks, Sections needs, Json? defaultArguments, IReadOnlyList<Arg> arguments, Func<Json, StopRule> create)
        {
            Name = name;
            Description = description;
            EveryTicks = everyTicks;
            Needs = needs;
            DefaultArguments = defaultArguments;
            Arguments = arguments;
            Create = create;
        }

        public string Name { get; }

        public string Description { get; }

        public int EveryTicks { get; }

        public Sections Needs { get; }

        public Json? DefaultArguments { get; }

        public IReadOnlyList<Arg> Arguments { get; }

        public Func<Json, StopRule> Create { get; }

        public bool InDefaultList => DefaultArguments != null;
    }

    public abstract class StopRule
    {
        public StopKind Kind { get; internal set; } = null!;

        public virtual Refusal? Refuse(Observation start) => null;

        public abstract string? Begin(Observation start);

        public abstract Json? Check(Observation now);
    }

    public static class StopKinds
    {
        public static readonly IReadOnlyList<StopKind> All = new List<StopKind>
        {
            new StopKind(
                "hostile_count_up",
                "Stops when the number of standing hostiles goes up, from any number. Manhunter animals count.",
                1, Sections.EveryTick, Json.Object(), new Arg[0],
                arguments => new HostileCountUp()),
            new StopKind(
                "hostile_within",
                "Stops when a hostile comes within `cells` of a colonist.",
                1, Sections.EveryTick, Json.Object(("cells", 30)),
                new[] { Arg.Number("cells", "Distance in cells.", required: true, min: 1, max: 250) },
                arguments => new HostileWithin(arguments.Get("cells")!.AsNumber)),
            new StopKind(
                "colonist_injured",
                "Stops when a colonist gets a new injury or an injury gets worse.",
                1, Sections.EveryTick, Json.Object(),
                new[] { Arg.Number("minSeverity", "Ignore injuries that grow by less than this. Default 0.", min: 0, max: 100) },
                arguments => new ColonistInjured(arguments.NumberOrNull("minSeverity") ?? 0)),
            new StopKind(
                "colonist_downed",
                "Stops when a colonist becomes downed.",
                1, Sections.EveryTick, Json.Object(), new Arg[0],
                arguments => new ColonistDowned()),
            new StopKind(
                "mental_break",
                "Stops when a colonist starts a mental break or an animal on the map turns manhunter.",
                1, Sections.EveryTick, Json.Object(), new Arg[0],
                arguments => new MentalBreak()),
            new StopKind(
                "fire_near_colonist",
                "Stops when a new fire starts within `cells` of a colonist or a bed. Checked every 60 ticks.",
                60, new Sections { FiresAndBeds = true }, Json.Object(("cells", 12)),
                new[] { Arg.Number("cells", "Distance in cells.", required: true, min: 1, max: 250) },
                arguments => new FireNearColonist(arguments.Get("cells")!.AsNumber)),
            new StopKind(
                "bleed_out_under",
                "Stops when a colonist's time to bleed out falls below `hours`. Checked every 60 ticks.",
                60, Sections.EveryTick, Json.Object(("hours", 8)),
                new[] { Arg.Number("hours", "Game hours.", required: true, min: 0.1, max: 240) },
                arguments => new BleedOutUnder(arguments.Get("hours")!.AsNumber)),
            new StopKind(
                "food_runway_under",
                "Stops when the colony's food runway falls below `days`. Checked every 250 ticks.",
                250, new Sections { Food = true }, Json.Object(("days", 2)),
                new[] { Arg.Number("days", "Days of food.", required: true, min: 0.1, max: 100) },
                arguments => new FoodRunwayUnder(arguments.Get("days")!.AsNumber)),
            new StopKind(
                "fight_over",
                "Stops when no standing hostile is left on the map.",
                1, Sections.EveryTick, null, new Arg[0],
                arguments => new FightOver()),
            new StopKind(
                "job_done",
                "Stops when the given colonist's current job ends.",
                1, Sections.EveryTick, null,
                new[] { Arg.Text("pawnId", "The colonist's id, such as Human997.", required: true) },
                arguments => new JobDone(arguments.Get("pawnId")!.AsText)),
            new StopKind(
                "letter",
                "Stops when any letter arrives.",
                1, Sections.EveryTick, Json.Object(), new Arg[0],
                arguments => new LetterArrived()),
        };

        public static StopKind Named(string name) => All.First(kind => kind.Name == name);

        public static StopRule Create(string name, Json arguments)
        {
            StopKind kind = Named(name);
            StopRule rule = kind.Create(arguments);
            rule.Kind = kind;
            return rule;
        }

        public static List<StopRule> DefaultList()
        {
            return All.Where(kind => kind.InDefaultList).Select(kind => Create(kind.Name, kind.DefaultArguments!)).ToList();
        }

        public static IReadOnlyList<ArgVariant> Variants()
        {
            return All.Select(kind => new ArgVariant(kind.Name, kind.Description, kind.Arguments)).ToList();
        }

        internal static List<HostileSeen> Standing(Observation seen) => seen.Hostiles.Where(hostile => !hostile.Downed).ToList();

        internal static Json Hostile(HostileSeen hostile, IEnumerable<ColonistSeen> colonists)
        {
            ColonistSeen? nearest = Facts.NearestColonist(hostile.X, hostile.Z, colonists, out double cells);
            return Json.Object(
                ("id", hostile.Id),
                ("label", hostile.Label),
                ("kind", hostile.Kind),
                ("why", hostile.Why),
                ("x", hostile.X),
                ("z", hostile.Z),
                ("downed", hostile.Downed),
                ("moveSpeedCellsPerSecond", Facts.Round(hostile.MoveSpeedCellsPerSecond, 2)),
                ("nearestColonist", nearest == null ? Json.Null : Json.Object(("id", nearest.Id), ("name", nearest.Name), ("cells", Facts.Round(cells, 1)))));
        }

        internal static Json Colonist(ColonistSeen colonist)
        {
            return Json.Object(
                ("id", colonist.Id),
                ("name", colonist.Name),
                ("x", colonist.X),
                ("z", colonist.Z),
                ("downed", colonist.Downed),
                ("hoursToBleedOut", Facts.Round(Facts.HoursToBleedOut(colonist.TicksUntilBleedOut), 1)));
        }

        internal static Json Helpers(ColonistSeen hurt, IEnumerable<ColonistSeen> colonists)
        {
            return Json.List(colonists
                .Where(other => other.Id != hurt.Id && !other.Downed && other.MentalState == null)
                .Select(other => Json.Object(
                    ("id", other.Id),
                    ("name", other.Name),
                    ("cells", Facts.Round(Facts.Cells(hurt.X, hurt.Z, other.X, other.Z), 1)))));
        }
    }

    internal sealed class HostileCountUp : StopRule
    {
        private HashSet<string> standingBefore = new HashSet<string>();

        public override string? Begin(Observation start)
        {
            standingBefore = new HashSet<string>(StopKinds.Standing(start).Select(hostile => hostile.Id));
            return null;
        }

        public override Json? Check(Observation now)
        {
            List<HostileSeen> standing = StopKinds.Standing(now);
            int before = standingBefore.Count;
            List<HostileSeen> arrived = standing.Where(hostile => !standingBefore.Contains(hostile.Id)).ToList();
            standingBefore = new HashSet<string>(standing.Select(hostile => hostile.Id));
            if (standing.Count <= before)
            {
                return null;
            }
            return Json.Object(
                ("hostilesBefore", before),
                ("hostilesNow", standing.Count),
                ("new", Json.List(arrived.Select(hostile => StopKinds.Hostile(hostile, now.Colonists)))));
        }
    }

    internal sealed class HostileWithin : StopRule
    {
        private readonly double cells;
        private HashSet<string> withinBefore = new HashSet<string>();

        public HostileWithin(double cells)
        {
            this.cells = cells;
        }

        public override string? Begin(Observation start)
        {
            List<HostileSeen> within = Within(start);
            withinBefore = new HashSet<string>(within.Select(hostile => hostile.Id));
            if (within.Count == 0)
            {
                return null;
            }
            HostileSeen first = within[0];
            ColonistSeen? nearest = Facts.NearestColonist(first.X, first.Z, start.Colonists, out double distance);
            return first.Label + " was " + Facts.Round(distance, 1) + " cells from " + nearest?.Name + ".";
        }

        public override Json? Check(Observation now)
        {
            List<HostileSeen> within = Within(now);
            HostileSeen? arrived = within.FirstOrDefault(hostile => !withinBefore.Contains(hostile.Id));
            withinBefore = new HashSet<string>(within.Select(hostile => hostile.Id));
            if (arrived == null)
            {
                return null;
            }
            return Json.Object(("cells", cells), ("hostile", StopKinds.Hostile(arrived, now.Colonists)));
        }

        private List<HostileSeen> Within(Observation seen)
        {
            return StopKinds.Standing(seen)
                .Where(hostile => seen.Colonists.Any(colonist => Facts.Cells(hostile.X, hostile.Z, colonist.X, colonist.Z) <= cells))
                .ToList();
        }
    }

    internal sealed class ColonistInjured : StopRule
    {
        private readonly double minSeverity;
        private Dictionary<string, Dictionary<int, double>> severityBefore = new Dictionary<string, Dictionary<int, double>>();

        public ColonistInjured(double minSeverity)
        {
            this.minSeverity = minSeverity;
        }

        public override string? Begin(Observation start)
        {
            severityBefore = Severities(start);
            return null;
        }

        public override Json? Check(Observation now)
        {
            Json? fired = null;
            foreach (ColonistSeen colonist in now.Colonists)
            {
                if (fired != null || !severityBefore.TryGetValue(colonist.Id, out Dictionary<int, double>? before))
                {
                    continue;
                }
                foreach (InjurySeen injury in colonist.Injuries)
                {
                    bool isNew = !before.TryGetValue(injury.Id, out double old);
                    double growth = injury.Severity - (isNew ? 0 : old);
                    if (growth > 0.0001 && growth >= minSeverity)
                    {
                        fired = Json.Object(
                            ("colonist", StopKinds.Colonist(colonist)),
                            ("injury", Json.Object(
                                ("label", injury.Label),
                                ("part", injury.Part),
                                ("severity", Facts.Round(injury.Severity, 2)),
                                ("new", isNew))));
                        break;
                    }
                }
            }
            severityBefore = Severities(now);
            return fired;
        }

        private static Dictionary<string, Dictionary<int, double>> Severities(Observation seen)
        {
            Dictionary<string, Dictionary<int, double>> result = new Dictionary<string, Dictionary<int, double>>();
            foreach (ColonistSeen colonist in seen.Colonists)
            {
                Dictionary<int, double> injuries = new Dictionary<int, double>();
                foreach (InjurySeen injury in colonist.Injuries)
                {
                    injuries[injury.Id] = injury.Severity;
                }
                result[colonist.Id] = injuries;
            }
            return result;
        }
    }

    internal sealed class ColonistDowned : StopRule
    {
        private Dictionary<string, bool> downedBefore = new Dictionary<string, bool>();

        public override string? Begin(Observation start)
        {
            downedBefore = start.Colonists.ToDictionary(colonist => colonist.Id, colonist => colonist.Downed);
            List<string> downed = start.Colonists.Where(colonist => colonist.Downed).Select(colonist => colonist.Name).ToList();
            return downed.Count == 0 ? null : string.Join(", ", downed) + " was downed at the start.";
        }

        public override Json? Check(Observation now)
        {
            ColonistSeen? fell = now.Colonists.FirstOrDefault(colonist =>
                colonist.Downed && downedBefore.TryGetValue(colonist.Id, out bool wasDowned) && !wasDowned);
            downedBefore = now.Colonists.ToDictionary(colonist => colonist.Id, colonist => colonist.Downed);
            if (fell == null)
            {
                return null;
            }
            return Json.Object(("colonist", StopKinds.Colonist(fell)), ("helpers", StopKinds.Helpers(fell, now.Colonists)));
        }
    }

    internal sealed class MentalBreak : StopRule
    {
        private Dictionary<string, string?> stateBefore = new Dictionary<string, string?>();
        private HashSet<string> manhuntersBefore = new HashSet<string>();

        public override string? Begin(Observation start)
        {
            Remember(start);
            List<string> breaking = start.Colonists
                .Where(colonist => colonist.MentalState != null)
                .Select(colonist => colonist.Name + " (" + colonist.MentalState + ")")
                .ToList();
            return breaking.Count == 0 ? null : string.Join(", ", breaking) + " was in a mental state at the start.";
        }

        public override Json? Check(Observation now)
        {
            ColonistSeen? broke = now.Colonists.FirstOrDefault(colonist =>
                colonist.MentalState != null
                && stateBefore.TryGetValue(colonist.Id, out string? before)
                && before != colonist.MentalState);
            HostileSeen? turned = now.Hostiles.FirstOrDefault(hostile => hostile.Why == "manhunter" && !manhuntersBefore.Contains(hostile.Id));
            Remember(now);
            if (broke != null)
            {
                return Json.Object(("pawn", Json.Object(
                    ("id", broke.Id),
                    ("name", broke.Name),
                    ("kind", "colonist"),
                    ("mentalState", broke.MentalState))));
            }
            if (turned != null)
            {
                return Json.Object(("pawn", Json.Object(
                    ("id", turned.Id),
                    ("name", turned.Label),
                    ("kind", turned.Kind),
                    ("mentalState", "manhunter"))));
            }
            return null;
        }

        private void Remember(Observation seen)
        {
            stateBefore = seen.Colonists.ToDictionary(colonist => colonist.Id, colonist => colonist.MentalState);
            manhuntersBefore = new HashSet<string>(seen.Hostiles.Where(hostile => hostile.Why == "manhunter").Select(hostile => hostile.Id));
        }
    }

    internal sealed class FireNearColonist : StopRule
    {
        private readonly double cells;
        private HashSet<string> nearBefore = new HashSet<string>();

        public FireNearColonist(double cells)
        {
            this.cells = cells;
        }

        public override string? Begin(Observation start)
        {
            List<(SpotSeen Fire, Json Near)> near = Near(start);
            nearBefore = new HashSet<string>(near.Select(pair => pair.Fire.Id));
            return near.Count == 0 ? null : near.Count + " fire(s) burned within " + cells + " cells of a colonist or bed at the start.";
        }

        public override Json? Check(Observation now)
        {
            if (now.Fires == null)
            {
                return null;
            }
            List<(SpotSeen Fire, Json Near)> near = Near(now);
            (SpotSeen Fire, Json Near) started = near.FirstOrDefault(pair => !nearBefore.Contains(pair.Fire.Id));
            nearBefore = new HashSet<string>(near.Select(pair => pair.Fire.Id));
            if (started.Fire == null)
            {
                return null;
            }
            return Json.Object(
                ("fire", Json.Object(("id", started.Fire.Id), ("x", started.Fire.X), ("z", started.Fire.Z))),
                ("near", started.Near));
        }

        private List<(SpotSeen Fire, Json Near)> Near(Observation seen)
        {
            List<(SpotSeen, Json)> result = new List<(SpotSeen, Json)>();
            foreach (SpotSeen fire in seen.Fires ?? new List<SpotSeen>())
            {
                ColonistSeen? colonist = seen.Colonists.FirstOrDefault(candidate => Facts.Cells(fire.X, fire.Z, candidate.X, candidate.Z) <= cells);
                if (colonist != null)
                {
                    result.Add((fire, Json.Object(("kind", "colonist"), ("id", colonist.Id), ("name", colonist.Name), ("cells", Facts.Round(Facts.Cells(fire.X, fire.Z, colonist.X, colonist.Z), 1)))));
                    continue;
                }
                SpotSeen? bed = (seen.Beds ?? new List<SpotSeen>()).FirstOrDefault(candidate => Facts.Cells(fire.X, fire.Z, candidate.X, candidate.Z) <= cells);
                if (bed != null)
                {
                    result.Add((fire, Json.Object(("kind", "bed"), ("id", bed.Id), ("name", bed.Label), ("cells", Facts.Round(Facts.Cells(fire.X, fire.Z, bed.X, bed.Z), 1)))));
                }
            }
            return result;
        }
    }

    internal sealed class BleedOutUnder : StopRule
    {
        private readonly double hours;
        private HashSet<string> belowBefore = new HashSet<string>();

        public BleedOutUnder(double hours)
        {
            this.hours = hours;
        }

        public override string? Begin(Observation start)
        {
            List<ColonistSeen> below = Below(start);
            belowBefore = new HashSet<string>(below.Select(colonist => colonist.Id));
            if (below.Count == 0)
            {
                return null;
            }
            return string.Join(", ", below.Select(colonist => colonist.Name + " would bleed out in " + Facts.Round(Facts.HoursToBleedOut(colonist.TicksUntilBleedOut), 1) + " hours")) + " at the start.";
        }

        public override Json? Check(Observation now)
        {
            List<ColonistSeen> below = Below(now);
            ColonistSeen? dropped = below.FirstOrDefault(colonist => !belowBefore.Contains(colonist.Id));
            belowBefore = new HashSet<string>(below.Select(colonist => colonist.Id));
            if (dropped == null)
            {
                return null;
            }
            return Json.Object(("hours", hours), ("colonist", StopKinds.Colonist(dropped)), ("helpers", StopKinds.Helpers(dropped, now.Colonists)));
        }

        private List<ColonistSeen> Below(Observation seen)
        {
            return seen.Colonists.Where(colonist =>
            {
                double? left = Facts.HoursToBleedOut(colonist.TicksUntilBleedOut);
                return left.HasValue && left.Value < hours;
            }).ToList();
        }
    }

    internal sealed class FoodRunwayUnder : StopRule
    {
        private readonly double days;
        private bool belowBefore;

        public FoodRunwayUnder(double days)
        {
            this.days = days;
        }

        public override string? Begin(Observation start)
        {
            belowBefore = Below(start.Food);
            return belowBefore ? "The food runway was " + Facts.Round(Facts.RunwayDays(start.Food!), 1) + " days at the start." : null;
        }

        public override Json? Check(Observation now)
        {
            if (now.Food == null)
            {
                return null;
            }
            bool below = Below(now.Food);
            bool fired = below && !belowBefore;
            belowBefore = below;
            if (!fired)
            {
                return null;
            }
            return Json.Object(
                ("days", days),
                ("runwayDays", Facts.Round(Facts.RunwayDays(now.Food), 1)),
                ("nutrition", Facts.Round(now.Food.Nutrition, 1)),
                ("eaters", now.Food.Eaters));
        }

        private bool Below(FoodSeen? food)
        {
            double? runway = food == null ? null : Facts.RunwayDays(food);
            return runway.HasValue && runway.Value < days;
        }
    }

    internal sealed class FightOver : StopRule
    {
        private int standingBefore;

        public override string? Begin(Observation start)
        {
            standingBefore = StopKinds.Standing(start).Count;
            return standingBefore == 0 ? "No standing hostile was on the map at the start." : null;
        }

        public override Json? Check(Observation now)
        {
            int standing = StopKinds.Standing(now).Count;
            bool fired = standing == 0 && standingBefore > 0;
            standingBefore = standing;
            if (!fired)
            {
                return null;
            }
            return Json.Object(
                ("hostilesNow", 0),
                ("downedHostiles", Json.List(now.Hostiles.Select(hostile => StopKinds.Hostile(hostile, now.Colonists)))));
        }
    }

    internal sealed class JobDone : StopRule
    {
        private readonly string pawnId;
        private int? jobAtStart;
        private string? jobTextAtStart;

        public JobDone(string pawnId)
        {
            this.pawnId = pawnId;
        }

        public override Refusal? Refuse(Observation start)
        {
            if (start.Colonists.Any(colonist => colonist.Id == pawnId))
            {
                return null;
            }
            return new Refusal(
                RefusalCode.NotFound,
                "No colonist on the map has the id " + pawnId + ".",
                "Use a colonist id from snapshot, such as " + (start.Colonists.FirstOrDefault()?.Id ?? "Human997") + ".");
        }

        public override string? Begin(Observation start)
        {
            ColonistSeen colonist = start.Colonists.First(candidate => candidate.Id == pawnId);
            jobAtStart = colonist.JobId;
            jobTextAtStart = colonist.JobText;
            return jobAtStart == null ? colonist.Name + " had no job at the start, so job_done cannot fire." : null;
        }

        public override Json? Check(Observation now)
        {
            if (jobAtStart == null)
            {
                return null;
            }
            ColonistSeen? colonist = now.Colonists.FirstOrDefault(candidate => candidate.Id == pawnId);
            if (colonist != null && colonist.JobId == jobAtStart)
            {
                return null;
            }
            return Json.Object(
                ("pawnId", pawnId),
                ("onMap", colonist != null),
                ("jobBefore", jobTextAtStart),
                ("jobNow", colonist?.JobText));
        }
    }

    internal sealed class LetterArrived : StopRule
    {
        private HashSet<int> lettersBefore = new HashSet<int>();

        public override string? Begin(Observation start)
        {
            lettersBefore = new HashSet<int>(start.Letters.Select(letter => letter.Id));
            return null;
        }

        public override Json? Check(Observation now)
        {
            LetterSeen? arrived = now.Letters.FirstOrDefault(letter => !lettersBefore.Contains(letter.Id));
            lettersBefore = new HashSet<int>(now.Letters.Select(letter => letter.Id));
            if (arrived == null)
            {
                return null;
            }
            return Json.Object(("letter", Json.Object(("id", arrived.Id), ("label", arrived.Label))));
        }
    }
}
