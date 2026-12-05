using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public sealed class SavedGoal : IExposable
    {
        public int Number;
        public bool LongTerm;
        public string Text = "";
        public string DoneWhen = "";
        public int SetOnDay;

        public static SavedGoal From(Goal goal)
        {
            return new SavedGoal { Number = goal.Number, LongTerm = goal.Term == GoalTerm.Long, Text = goal.Text, DoneWhen = goal.DoneWhen, SetOnDay = goal.SetOnDay };
        }

        public Goal ToGoal()
        {
            return new Goal(Number, LongTerm ? GoalTerm.Long : GoalTerm.Short, Text ?? "", DoneWhen ?? "", SetOnDay);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref Number, "number");
            Scribe_Values.Look(ref LongTerm, "longTerm");
            Scribe_Values.Look(ref Text, "text", "");
            Scribe_Values.Look(ref DoneWhen, "doneWhen", "");
            Scribe_Values.Look(ref SetOnDay, "setOnDay");
        }
    }

    public sealed class SavedTrackedOrder : IExposable
    {
        public string Order = "";
        public string Kind = "";
        public int GivenTick;
        public int LastSteps;
        public int LastAdvanceTick;
        public string Id = "";
        public List<string>? Blueprints;

        public static SavedTrackedOrder From(TrackedOrder order)
        {
            var saved = new SavedTrackedOrder { Order = order.Order, GivenTick = order.GivenTick, LastSteps = order.LastSteps, LastAdvanceTick = order.LastAdvanceTick };
            switch (order.Target)
            {
                case BlueprintsTarget blueprints:
                    saved.Kind = "blueprints";
                    saved.Blueprints = blueprints.Placed.Select(placed => placed.DefName + "|" + (placed.IsFloor ? "floor" : "thing") + "|" + placed.X + "|" + placed.Z).ToList();
                    break;
                case BillTarget bill:
                    saved.Kind = "bill";
                    saved.Id = bill.BillId;
                    break;
                case StockpileTarget stockpile:
                    saved.Kind = "stockpile";
                    saved.Id = stockpile.ZoneId.ToString();
                    break;
                case ResearchTarget research:
                    saved.Kind = "research";
                    saved.Id = research.ProjectDefName;
                    break;
            }
            return saved;
        }

        public TrackedOrder? ToOrder()
        {
            OrderTarget? target = Kind switch
            {
                "blueprints" => new BlueprintsTarget((Blueprints ?? new List<string>()).Select(ReadBlueprint).OfType<PlacedBlueprint>().ToList()),
                "bill" => new BillTarget(Id ?? ""),
                "stockpile" => int.TryParse(Id, out int zoneId) ? new StockpileTarget(zoneId) : null,
                "research" => new ResearchTarget(Id ?? ""),
                _ => null,
            };
            return target == null ? null : new TrackedOrder(Order ?? "", target, GivenTick, LastSteps, LastAdvanceTick);
        }

        private static PlacedBlueprint? ReadBlueprint(string saved)
        {
            string[] parts = (saved ?? "").Split('|');
            if (parts.Length != 4 || !int.TryParse(parts[2], out int x) || !int.TryParse(parts[3], out int z))
                return null;
            return new PlacedBlueprint(parts[0], parts[1] == "floor", x, z);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref Order, "order", "");
            Scribe_Values.Look(ref Kind, "kind", "");
            Scribe_Values.Look(ref GivenTick, "givenTick");
            Scribe_Values.Look(ref LastSteps, "lastSteps");
            Scribe_Values.Look(ref LastAdvanceTick, "lastAdvanceTick");
            Scribe_Values.Look(ref Id, "id", "");
            Scribe_Collections.Look(ref Blueprints, "blueprints", LookMode.Value);
        }
    }

    public sealed class SavedDay : IExposable
    {
        public int Day;
        public List<string>? Raids;
        public int HostilesKilled;
        public int HostilesDowned;
        public int HostilesFled;
        public int HostilesStillHere;
        public List<string>? Downed;
        public List<string>? BadlyHurt;
        public List<string>? Died;
        public List<string>? Joined;
        public List<string>? Left;
        public List<string>? BuiltLabels;
        public List<int>? BuiltCounts;
        public List<string>? GoalsSet;
        public List<string>? GoalsClosed;
        public List<string>? EventsAnswered;

        public static SavedDay From(DayRecord day)
        {
            return new SavedDay
            {
                Day = day.Day,
                Raids = day.Raids.ToList(),
                HostilesKilled = day.HostilesKilled,
                HostilesDowned = day.HostilesDowned,
                HostilesFled = day.HostilesFled,
                HostilesStillHere = day.HostilesStillHere,
                Downed = day.Downed.ToList(),
                BadlyHurt = day.BadlyHurt.ToList(),
                Died = day.Died.ToList(),
                Joined = day.Joined.ToList(),
                Left = day.Left.ToList(),
                BuiltLabels = day.Built.Select(each => each.Label).ToList(),
                BuiltCounts = day.Built.Select(each => each.Count).ToList(),
                GoalsSet = day.GoalsSet.ToList(),
                GoalsClosed = day.GoalsClosed.ToList(),
                EventsAnswered = day.EventsAnswered.ToList(),
            };
        }

        public DayRecord ToDay()
        {
            List<string> builtLabels = BuiltLabels ?? new List<string>();
            List<int> builtCounts = BuiltCounts ?? new List<int>();
            return new DayRecord(Day)
            {
                Raids = Texts(Raids),
                HostilesKilled = HostilesKilled,
                HostilesDowned = HostilesDowned,
                HostilesFled = HostilesFled,
                HostilesStillHere = HostilesStillHere,
                Downed = Texts(Downed),
                BadlyHurt = Texts(BadlyHurt),
                Died = Texts(Died),
                Joined = Texts(Joined),
                Left = Texts(Left),
                Built = builtLabels.Zip(builtCounts, (label, count) => new BuiltCount(label ?? "", count)).ToList(),
                GoalsSet = Texts(GoalsSet),
                GoalsClosed = Texts(GoalsClosed),
                EventsAnswered = Texts(EventsAnswered),
            };
        }

        private static List<string> Texts(List<string>? saved)
        {
            return (saved ?? new List<string>()).Where(text => text != null).ToList();
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref Day, "day");
            Scribe_Collections.Look(ref Raids, "raids", LookMode.Value);
            Scribe_Values.Look(ref HostilesKilled, "hostilesKilled");
            Scribe_Values.Look(ref HostilesDowned, "hostilesDowned");
            Scribe_Values.Look(ref HostilesFled, "hostilesFled");
            Scribe_Values.Look(ref HostilesStillHere, "hostilesStillHere");
            Scribe_Collections.Look(ref Downed, "downed", LookMode.Value);
            Scribe_Collections.Look(ref BadlyHurt, "badlyHurt", LookMode.Value);
            Scribe_Collections.Look(ref Died, "died", LookMode.Value);
            Scribe_Collections.Look(ref Joined, "joined", LookMode.Value);
            Scribe_Collections.Look(ref Left, "left", LookMode.Value);
            Scribe_Collections.Look(ref BuiltLabels, "builtLabels", LookMode.Value);
            Scribe_Collections.Look(ref BuiltCounts, "builtCounts", LookMode.Value);
            Scribe_Collections.Look(ref GoalsSet, "goalsSet", LookMode.Value);
            Scribe_Collections.Look(ref GoalsClosed, "goalsClosed", LookMode.Value);
            Scribe_Collections.Look(ref EventsAnswered, "eventsAnswered", LookMode.Value);
        }
    }
}
