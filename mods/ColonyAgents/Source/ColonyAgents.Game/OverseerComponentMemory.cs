using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public partial class OverseerComponent
    {
        private readonly GoalList goals = new GoalList();

        private static int Today()
        {
            return CallsPerDay.DayNumber(Find.TickManager.TicksGame);
        }

        private OverseerMemory Memory(IReadOnlyList<DecisionNote> orderNotes)
        {
            return new OverseerMemory(orderNotes)
            {
                Goals = goals.Open,
                Today = Today(),
            };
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
            if (Scribe.mode == LoadSaveMode.LoadingVars)
                goals.Restore((savedGoals ?? new List<SavedGoal>()).Where(goal => goal != null).Select(goal => goal.ToGoal()), nextGoalNumber);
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
}
