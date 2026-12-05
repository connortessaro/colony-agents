using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public abstract record OrderTarget;

    public sealed record PlacedBlueprint(string DefName, bool IsFloor, int X, int Z);

    public sealed record BlueprintsTarget(IReadOnlyList<PlacedBlueprint> Placed) : OrderTarget;

    public sealed record BillTarget(string BillId) : OrderTarget;

    public sealed record StockpileTarget(int ZoneId) : OrderTarget;

    public sealed record ResearchTarget(string ProjectDefName) : OrderTarget;

    public abstract record OrderProgress;

    public sealed record BlueprintProgress(int Built, int Frames, int Waiting, int Removed) : OrderProgress;

    public sealed record BillProgress(bool Exists, string Product, int InStock, int Keep) : OrderProgress;

    public sealed record StockpileProgress(bool Exists, int Cells, int CellsHolding, int StacksAccepted) : OrderProgress;

    public sealed record ResearchProgress(bool Finished, bool IsCurrent, int Percent) : OrderProgress;

    public abstract record StallCause;

    public sealed record NobodyDoesWork(string WorkType, bool NobodyCan) : StallCause;

    public sealed record NoResearchBench : StallCause;

    public sealed record MaterialShort(string Material, int Needed, int OnMap) : StallCause;

    public sealed record IngredientsMissing(IReadOnlyList<string> Ingredients) : StallCause;

    public sealed record CannotReach(string What, int X, int Z) : StallCause;

    public sealed record NoPower(string Building) : StallCause;

    public sealed record NothingToStore(int Forbidden) : StallCause;

    public sealed record OrderReading(OrderProgress Progress, IReadOnlyList<StallCause> Causes);

    public sealed record TrackedOrder(string Order, OrderTarget Target, int GivenTick, int LastSteps, int LastAdvanceTick);

    public enum OrderState
    {
        Open,
        Finished,
        Gone,
    }

    public sealed record OrderProgressReport(IReadOnlyList<string> Lines, IReadOnlyList<OrderTarget> Ended);

    public sealed class OrderOutcomes
    {
        public const string Header = "Progress of my orders, read from the game:";
        public const int MostTracked = 10;
        public const int TicksPerHour = 2500;
        public const int StallTicks = 6 * TicksPerHour;
        public const int GiveUpTicks = 3 * CallsPerDay.TicksPerDay;
        private const int MostOrderCharacters = 100;

        private readonly List<TrackedOrder> tracked = new List<TrackedOrder>();

        public IReadOnlyList<TrackedOrder> Tracked => tracked;

        public void Track(string order, OrderTarget target, int tick, OrderProgress now)
        {
            tracked.RemoveAll(each => each.Target == target);
            tracked.Add(new TrackedOrder(SafeText.Cap(order, MostOrderCharacters), target, tick, OutcomeRules.Steps(now), tick));
            while (tracked.Count > MostTracked)
                tracked.RemoveAt(0);
        }

        public void Restore(IEnumerable<TrackedOrder> saved)
        {
            tracked.Clear();
            tracked.AddRange(saved);
            while (tracked.Count > MostTracked)
                tracked.RemoveAt(0);
        }

        public void Forget(IEnumerable<OrderTarget> ended)
        {
            var endedTargets = ended.ToHashSet();
            tracked.RemoveAll(order => endedTargets.Contains(order.Target));
        }

        public OrderProgressReport Update(Func<TrackedOrder, OrderReading> read, int tick)
        {
            var lines = new List<string>();
            var ended = new List<OrderTarget>();
            foreach (TrackedOrder order in tracked.ToList())
            {
                OrderReading reading = read(order);
                string name = order.Order + " (day " + CallsPerDay.DayNumber(order.GivenTick) + ")";
                string progress = OutcomeRules.ProgressText(reading.Progress);
                OrderState state = OutcomeRules.State(reading.Progress);
                if (state != OrderState.Open)
                {
                    lines.Add(name + ": " + (state == OrderState.Finished ? "finished, " : "gone, ") + progress);
                    ended.Add(order.Target);
                    continue;
                }
                int steps = OutcomeRules.Steps(reading.Progress);
                TrackedOrder now = steps > order.LastSteps
                    ? order with { LastSteps = steps, LastAdvanceTick = tick }
                    : order with { LastSteps = steps };
                tracked[tracked.IndexOf(order)] = now;
                int idleTicks = tick - now.LastAdvanceTick;
                if (idleTicks >= GiveUpTicks)
                {
                    lines.Add(name + ": given up after " + idleTicks / CallsPerDay.TicksPerDay + " days without progress, " + progress + ". Likely cause: " + OutcomeRules.CauseText(reading.Causes));
                    ended.Add(now.Target);
                }
                else if (idleTicks >= StallTicks)
                {
                    lines.Add(name + ": no progress for " + idleTicks / TicksPerHour + " hours, " + progress + ". Likely cause: " + OutcomeRules.CauseText(reading.Causes));
                }
                else
                {
                    lines.Add(name + ": " + progress);
                }
            }
            return new OrderProgressReport(lines, ended);
        }

        public static string Section(IReadOnlyList<string> lines)
        {
            var text = new StringBuilder(Header).Append('\n');
            foreach (string line in lines)
                text.Append("  ").Append(line).Append('\n');
            return text.ToString().TrimEnd('\n');
        }
    }

    public static class OutcomeRules
    {
        private const int MostCausesShown = 2;

        private static readonly Type[] CauseOrder =
        {
            typeof(NobodyDoesWork),
            typeof(NoResearchBench),
            typeof(MaterialShort),
            typeof(IngredientsMissing),
            typeof(CannotReach),
            typeof(NoPower),
            typeof(NothingToStore),
        };

        public static OrderState State(OrderProgress progress)
        {
            switch (progress)
            {
                case BlueprintProgress blueprints when blueprints.Frames + blueprints.Waiting > 0:
                    return OrderState.Open;
                case BlueprintProgress blueprints:
                    return blueprints.Built > 0 ? OrderState.Finished : OrderState.Gone;
                case BillProgress bill when !bill.Exists:
                    return OrderState.Gone;
                case BillProgress bill:
                    return bill.InStock >= bill.Keep ? OrderState.Finished : OrderState.Open;
                case StockpileProgress stockpile when !stockpile.Exists:
                    return OrderState.Gone;
                case StockpileProgress stockpile:
                    return stockpile.StacksAccepted > 0 ? OrderState.Finished : OrderState.Open;
                case ResearchProgress research when research.Finished:
                    return OrderState.Finished;
                case ResearchProgress research:
                    return research.IsCurrent ? OrderState.Open : OrderState.Gone;
                default:
                    return OrderState.Gone;
            }
        }

        public static int Steps(OrderProgress progress)
        {
            switch (progress)
            {
                case BlueprintProgress blueprints: return 2 * blueprints.Built + blueprints.Frames;
                case BillProgress bill: return bill.InStock;
                case StockpileProgress stockpile: return stockpile.StacksAccepted;
                case ResearchProgress research: return research.Percent;
                default: return 0;
            }
        }

        public static string ProgressText(OrderProgress progress)
        {
            switch (progress)
            {
                case BlueprintProgress blueprints:
                    return BlueprintText(blueprints);
                case BillProgress bill when !bill.Exists:
                    return "the bill was removed";
                case BillProgress bill:
                    return bill.InStock + " of " + bill.Keep + " " + bill.Product + " in stock";
                case StockpileProgress stockpile when !stockpile.Exists:
                    return "the stockpile was removed";
                case StockpileProgress stockpile:
                    return "holds " + stockpile.StacksAccepted + " stacks it accepts in " + stockpile.CellsHolding + " of " + stockpile.Cells + " cells";
                case ResearchProgress research when research.Finished:
                    return "research finished";
                case ResearchProgress research when !research.IsCurrent:
                    return "another project became current at " + research.Percent + "% researched";
                case ResearchProgress research:
                    return research.Percent + "% researched";
                default:
                    return "";
            }
        }

        public static string CauseText(IReadOnlyList<StallCause> causes)
        {
            if (causes.Count == 0)
                return "no cause found; the colonists may be busy with other work";
            return string.Join("; ", causes
                .OrderBy(cause => Array.IndexOf(CauseOrder, cause.GetType()))
                .Take(MostCausesShown)
                .Select(OneCause));
        }

        private static string BlueprintText(BlueprintProgress progress)
        {
            int placed = progress.Built + progress.Frames + progress.Waiting + progress.Removed;
            if (progress.Frames + progress.Waiting == 0 && progress.Built == 0)
                return "every blueprint was removed";
            var parts = new List<string> { progress.Built + " of " + placed + " built" };
            if (progress.Frames > 0)
                parts.Add(progress.Frames + " under construction");
            if (progress.Waiting > 0)
                parts.Add(progress.Waiting + " not started");
            if (progress.Removed > 0)
                parts.Add(progress.Removed + " removed");
            return string.Join(", ", parts);
        }

        private static string OneCause(StallCause cause)
        {
            switch (cause)
            {
                case NobodyDoesWork work when work.NobodyCan:
                    return "no colonist can do " + work.WorkType + " work";
                case NobodyDoesWork work:
                    return "no colonist has " + work.WorkType + " work on; set it with set_work";
                case NoResearchBench:
                    return "the colony has no research bench";
                case MaterialShort material:
                    return material.Needed + " " + material.Material + " needed, " + material.OnMap + " on the map";
                case IngredientsMissing ingredients:
                    return "ingredients missing: " + string.Join(", ", ingredients.Ingredients);
                case CannotReach unreachable:
                    return "no colonist can reach the " + unreachable.What + " at (" + unreachable.X + "," + unreachable.Z + ")";
                case NoPower power:
                    return "the " + power.Building + " has no power";
                case NothingToStore nothing when nothing.Forbidden > 0:
                    return "nothing it accepts lies outside storage except " + nothing.Forbidden + " forbidden stacks; unforbid them";
                case NothingToStore:
                    return "nothing it accepts lies outside storage";
                default:
                    return "";
            }
        }
    }
}
