using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public partial class OverseerComponent
    {
        private readonly GoalList goals = new GoalList();
        private readonly OrderOutcomes outcomes = new OrderOutcomes();

        private static int Today()
        {
            return CallsPerDay.DayNumber(Find.TickManager.TicksGame);
        }

        private OverseerMemory Memory(Map map, IReadOnlyList<DecisionNote> orderNotes)
        {
            return new OverseerMemory(orderNotes)
            {
                Goals = goals.Open,
                Today = Today(),
                OrderProgress = outcomes.Update(order => OrderProgressReader.Read(map, order.Target), Find.TickManager.TicksGame),
            };
        }

        internal ActionResult GiveOrder(Map map, List<Pawn> colonists, ColonistAction action)
        {
            HashSet<int> blueprintsBefore = OrderProgressReader.BlueprintIds(map);
            ActionResult result = OverseerOrders.Order(map, colonists, action);
            if (result is not Done done)
                return result;
            OrderTarget? target = done.Target ?? OrderProgressReader.NewBlueprints(map, blueprintsBefore);
            if (target != null)
                outcomes.Track(action.Line, target, Find.TickManager.TicksGame, OrderProgressReader.Read(map, target).Progress);
            return result;
        }

        internal ActionResult ChangeGoals(ColonistAction order)
        {
            return order is SetGoal set
                ? goals.Set(set, Today(), out _)
                : goals.Close((CloseGoal)order, Today(), out _);
        }

        private void ExposeMemory()
        {
            List<SavedGoal>? savedGoals = goals.Open.Select(SavedGoal.From).ToList();
            int nextGoalNumber = goals.NextNumber;
            Scribe_Collections.Look(ref savedGoals, "overseerGoals", LookMode.Deep);
            Scribe_Values.Look(ref nextGoalNumber, "overseerNextGoalNumber", 1);
            List<SavedTrackedOrder>? savedOrders = outcomes.Tracked.Select(SavedTrackedOrder.From).ToList();
            Scribe_Collections.Look(ref savedOrders, "overseerTrackedOrders", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                goals.Restore((savedGoals ?? new List<SavedGoal>()).Where(goal => goal != null).Select(goal => goal.ToGoal()), nextGoalNumber);
                outcomes.Restore((savedOrders ?? new List<SavedTrackedOrder>()).Select(order => order?.ToOrder()).OfType<TrackedOrder>());
            }
        }
    }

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
}
