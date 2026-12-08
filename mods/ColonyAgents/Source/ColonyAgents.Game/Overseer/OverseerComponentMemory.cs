using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public partial class OverseerComponent
    {
        private const int MostAnswerCharacters = 80;

        private readonly GoalList goals = new GoalList();
        private readonly OrderOutcomes outcomes = new OrderOutcomes();
        private readonly DayLog dayLog = new DayLog();
        private readonly Dictionary<int, Pawn> colonistsSeen = new Dictionary<int, Pawn>();
        private readonly HashSet<Pawn> hostilesSeen = new HashSet<Pawn>();
        private bool colonistsSeenOnce;
        private DayRecord? today;
        private int todayFirstThingId;

        private static int Today()
        {
            return GameTime.DayNumber(Find.TickManager.TicksGame);
        }

        private OverseerMemory Memory(IReadOnlyList<DecisionNote> orderNotes, IReadOnlyList<string> orderProgress)
        {
            return new OverseerMemory(orderNotes)
            {
                Goals = goals.Open,
                Today = Today(),
                OrderProgress = orderProgress,
                Days = dayLog.Days,
                FromColonists = wakes.Messages.Recent(Find.TickManager.TicksGame),
            };
        }

        internal ActionResult GiveOrder(Map map, List<Pawn> colonists, ColonistAction action)
        {
            switch (action)
            {
                case SetGoal or CloseGoal:
                    return ChangeGoals(action);
                case Wait:
                    return new Done("no new orders");
            }
            HashSet<int> blueprintsBefore = OrderProgressReader.BlueprintIds(map);
            ActionResult result = OverseerOrders.Order(map, colonists, action, Defenders);
            if (result is not Done done)
                return result;
            OrderTarget? target = done.Target ?? OrderProgressReader.NewBlueprints(map, blueprintsBefore);
            if (target != null)
                outcomes.Track(action.Line, target, Find.TickManager.TicksGame, OrderProgressReader.Read(map, target).Progress);
            if (action is AnswerEvent && today != null)
                today = today with { EventsAnswered = DayRecord.With(today.EventsAnswered, SafeText.Cap(done.Description, MostAnswerCharacters)) };
            return result;
        }

        private ActionResult ChangeGoals(ColonistAction order)
        {
            ActionResult result = order is SetGoal set
                ? goals.Set(set, Today(), out GoalChange? change)
                : goals.Close((CloseGoal)order, Today(), out change);
            if (change == null)
                return result;
            if (today != null)
                today = today.WithGoalChange(change);
            MindsLog.Write(MindLogLine.Goal(Find.TickManager.TicksGame, change));
            return result;
        }

        private void WatchDay(int tick)
        {
            Map? map = Find.AnyPlayerHomeMap;
            if (map == null)
                return;
            int day = GameTime.DayNumber(tick);
            if (today == null)
            {
                StartDay(map, day);
            }
            else if (day > today.Day)
            {
                FinishDay(map, tick, today);
                StartDay(map, day);
            }
            SeeColonists();
            foreach (Pawn hostile in Defense.ActiveHostiles(map).OfType<Pawn>())
                hostilesSeen.Add(hostile);
        }

        private void StartDay(Map map, int day)
        {
            today = new DayRecord(day);
            todayFirstThingId = DayReader.LastThingId(map);
        }

        private void FinishDay(Map map, int tick, DayRecord ending)
        {
            DayRecord finished = ending with
            {
                Raids = DayReader.ThreatLetters(ending.Day),
                Built = DayReader.BuiltSince(map, todayFirstThingId),
                HostilesKilled = hostilesSeen.Count(pawn => pawn.Dead),
                HostilesDowned = hostilesSeen.Count(pawn => !pawn.Dead && pawn.Downed),
                HostilesFled = hostilesSeen.Count(pawn => !pawn.Dead && !pawn.Downed && pawn.MapHeld != map),
                HostilesStillHere = hostilesSeen.Count(pawn => !pawn.Dead && !pawn.Downed && pawn.MapHeld == map),
            };
            hostilesSeen.RemoveWhere(pawn => pawn.Dead || pawn.Downed || pawn.MapHeld != map);
            dayLog.Add(finished);
            MindsLog.Write(MindLogLine.Day(tick, finished));
        }

        private void SeeColonists()
        {
            if (today == null)
                return;
            List<Pawn> now = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists_NoCryptosleep;
            if (colonistsSeenOnce)
            {
                foreach (Pawn joined in now.Where(pawn => !colonistsSeen.ContainsKey(pawn.thingIDNumber)))
                    today = today with { Joined = DayRecord.With(today.Joined, joined.LabelShort) };
                HashSet<int> stillHere = now.Select(pawn => pawn.thingIDNumber).ToHashSet();
                foreach (Pawn gone in colonistsSeen.Values.Where(pawn => !stillHere.Contains(pawn.thingIDNumber)))
                    today = gone.Dead
                        ? today with { Died = DayRecord.With(today.Died, gone.LabelShort) }
                        : today with { Left = DayRecord.With(today.Left, gone.LabelShort) };
            }
            colonistsSeen.Clear();
            foreach (Pawn pawn in now)
                colonistsSeen[pawn.thingIDNumber] = pawn;
            colonistsSeenOnce = true;
            foreach (Pawn pawn in now.Where(pawn => pawn.Spawned))
            {
                if (pawn.Downed)
                    today = today with { Downed = DayRecord.With(today.Downed, pawn.LabelShort) };
                if (BodyReader.HealthPercent(pawn) < DayLog.BadlyHurtBelowHealthPercent)
                    today = today with { BadlyHurt = DayRecord.With(today.BadlyHurt, pawn.LabelShort) };
            }
        }

        public override void ExposeData()
        {
            List<SavedGoal>? savedGoals = goals.Open.Select(SavedGoal.From).ToList();
            int nextGoalNumber = goals.NextNumber;
            List<SavedTrackedOrder>? savedOrders = outcomes.Tracked.Select(SavedTrackedOrder.From).ToList();
            List<SavedDay>? savedDays = dayLog.Days.Select(SavedDay.From).ToList();
            SavedDay? savedToday = today == null ? null : SavedDay.From(today);
            List<SavedDecision>? savedLastOrders = orders.Notes.Select(SavedDecision.From).ToList();
            OverseerMode mode = control.Mode;
            string stopReason = control.StopReason;
            List<int>? defenderIds = Defenders.ToList();
            Scribe_Collections.Look(ref savedLastOrders, "overseerLastOrders", LookMode.Deep);
            Scribe_Collections.Look(ref savedGoals, "overseerGoals", LookMode.Deep);
            Scribe_Values.Look(ref nextGoalNumber, "overseerNextGoalNumber", 1);
            Scribe_Collections.Look(ref savedOrders, "overseerTrackedOrders", LookMode.Deep);
            Scribe_Collections.Look(ref savedDays, "overseerDayLog", LookMode.Deep);
            Scribe_Deep.Look(ref savedToday, "overseerToday");
            Scribe_Values.Look(ref todayFirstThingId, "overseerTodayFirstThingId");
            Scribe_Values.Look(ref mode, "overseerMode", OverseerMode.Off);
            Scribe_Values.Look(ref stopReason, "overseerStopReason", "");
            Scribe_Collections.Look(ref defenderIds, "overseerDefenders", LookMode.Value);
            if (Scribe.mode != LoadSaveMode.LoadingVars)
                return;
            goals.Restore((savedGoals ?? new List<SavedGoal>()).Where(goal => goal != null).Select(goal => goal.ToGoal()), nextGoalNumber);
            outcomes.Restore((savedOrders ?? new List<SavedTrackedOrder>()).Select(order => order?.ToOrder()).OfType<TrackedOrder>());
            dayLog.Restore((savedDays ?? new List<SavedDay>()).Where(day => day != null).Select(day => day.ToDay()));
            today = savedToday?.ToDay();
            orders.AddSaved((savedLastOrders ?? new List<SavedDecision>()).Where(order => order != null).Select(order => order.ToNote()));
            control = new OverseerControl(mode, 0, stopReason ?? "");
            Defenders.Clear();
            if (defenderIds != null)
                Defenders.UnionWith(defenderIds);
        }
    }
}
