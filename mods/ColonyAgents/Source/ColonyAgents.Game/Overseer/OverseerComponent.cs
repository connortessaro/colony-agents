using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public partial class OverseerComponent : GameComponent
    {
        public const string Name = "Overseer";
        private const int MostOrdersPerTurn = 8;
        private const int MostOrdersRemembered = 16;

        private sealed record FinishedTurn(int LoadId, int Handovers, int Tick, string Prompt, IReadOnlyList<OrderTarget> EndedOrders, ToolSet Tools, ModelSettings Settings, ModelCallResult Result);

        private static int loadCounter;
        private static readonly ConcurrentQueue<FinishedTurn> finished = new ConcurrentQueue<FinishedTurn>();

        private readonly int loadId = Interlocked.Increment(ref loadCounter);
        private readonly RecentDecisions orders = new RecentDecisions(MostOrdersRemembered);
        private readonly OverseerWakes wakes = new OverseerWakes();
        private readonly TurnSchedule schedule;
        private readonly ResearchPace researchPace = new ResearchPace();
        internal readonly HashSet<int> Defenders = new HashSet<int>();
        private OverseerControl control = new OverseerControl(OverseerMode.Off, 0);

        public OverseerComponent(Verse.Game game)
        {
            schedule = new TurnSchedule(wakes);
        }

        internal bool Plays => control.Plays;

        internal StatusView Status()
        {
            return schedule.Status(control, Find.TickManager.TicksGame, Environment.TickCount64);
        }

        internal void PressPlay()
        {
            control = control.Hand(OverseerMode.Play);
            schedule.PlayPressed();
            Defenders.Clear();
            Log.Message("[ColonyAgents] the player pressed Play: the overseer plays the colony");
        }

        internal void TakeControl()
        {
            control = control.Hand(OverseerMode.Off);
            Log.Message("[ColonyAgents] the player took control: the overseer gives no more orders");
        }

        public override void GameComponentOnGUI()
        {
            if (!Find.WindowStack.IsOpen<OverseerStrip>())
                Find.WindowStack.Add(new OverseerStrip());
        }

        public override void GameComponentUpdate()
        {
            while (finished.TryDequeue(out FinishedTurn? turn))
                Apply(turn);
            if (Find.TickManager.Paused)
                AnswerEventsWhilePaused();
        }

        private void AnswerEventsWhilePaused()
        {
            if (!control.Plays)
                return;
            if (!schedule.IsDueWhilePaused(ChoiceLetters.WindowHoldsTheGame(), Environment.TickCount64))
                return;
            Log.Message("[ColonyAgents] Overseer wakes while the game is paused: an event window waits for an answer");
            TakeTurn(Find.TickManager.TicksGame);
        }

        public override void GameComponentTick()
        {
            int tick = Find.TickManager.TicksGame;
            if (tick % 60 != 0)
                return;
            WatchForTrouble();
            WatchForChoices();
            WatchDay(tick);
            if (!control.Plays)
                return;
            if (!schedule.IsDue(tick, Environment.TickCount64))
                return;
            TakeTurn(tick);
        }

        public override void ExposeData()
        {
            ExposeMemory();
            OverseerMode mode = control.Mode;
            string stopReason = control.StopReason;
            Scribe_Values.Look(ref mode, "overseerMode", OverseerMode.Off);
            Scribe_Values.Look(ref stopReason, "overseerStopReason", "");
            if (Scribe.mode == LoadSaveMode.LoadingVars)
                control = new OverseerControl(mode, 0, stopReason ?? "");
            List<int>? defenderIds = Defenders.ToList();
            Scribe_Collections.Look(ref defenderIds, "overseerDefenders", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                Defenders.Clear();
                if (defenderIds != null)
                    Defenders.UnionWith(defenderIds);
            }
        }

        private void WatchForTrouble()
        {
            Map? map = Find.AnyPlayerHomeMap;
            if (map == null)
                return;
            int hostiles = Defense.ActiveHostiles(map).Count;
            schedule.HostilesOnMap = hostiles > 0;
            IReadOnlyList<Trouble> begun = wakes.Trouble.See(TroubleRules.Find(TroubleReader.Read(map, hostiles)));
            if (begun.Count > 0)
                Log.Message("[ColonyAgents] Overseer wakes early: " + string.Join("; ", begun.Select(trouble => trouble.Cause)));
            Defense.ForgetUndrafted(map, Defenders);
            if (!DefendRules.ShouldStandDown(hostiles, Defense.DraftedDefenders(map, Defenders).Count, control.Plays))
                return;
            ActionResult result = Defense.StandDown(map, Defenders);
            orders.Add(new DecisionNote("stand_down (automatic: no hostile is left)", result));
            Log.Message("[ColonyAgents] Overseer: no hostile is left -> stand_down -> " + ActionText.FormatResult(result));
        }

        private void WatchForChoices()
        {
            if (wakes.Choices.See(ChoiceLetters.OpenNumbers()))
                Log.Message("[ColonyAgents] Overseer wakes early: a new event waits for an answer");
        }

        private void TakeTurn(int tick)
        {
            Map? map = Find.AnyPlayerHomeMap;
            if (map == null)
                return;
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned.ToList();
            if (colonists.Count == 0)
                return;
            ModelSettings? settings = ColonyAgentsMod.ReadModelFile(out string problem);
            if (settings == null)
            {
                Stop(problem);
                return;
            }
            OverseerFacts facts = OverseerFactsReader.Read(map, colonists, Defenders, wakes.Trouble.Active, researchPace);
            OrderProgressReport progress = outcomes.Update(order => OrderProgressReader.Read(map, order.Target), tick);
            string message = OverseerText.UserMessage(facts, Memory(orders.Notes, progress.Lines));
            bool pawnMindsPlay = ColonyAgentsMod.Settings.PawnMindsPlay;
            ToolSet tools = ToolSets.ForOverseer(pawnMindsPlay);
            string body = ChatRequest.BuildWithTools(settings, OverseerText.SystemFor(pawnMindsPlay), message, tools.Schema());
            Log.Message("[ColonyAgents] Overseer asks the model (" + wakes.Reason + ")");
            schedule.Sent();
            int turnLoadId = loadId;
            int turnHandovers = control.Handovers;
            ModelCall.Start(settings, body, result => finished.Enqueue(new FinishedTurn(turnLoadId, turnHandovers, tick, message, progress.Ended, tools, settings, result)));
        }

        private void Stop(string reason)
        {
            control = control.Stop(reason);
            Log.Message("[ColonyAgents] overseer turned off: " + reason);
            Messages.Message("Overseer turned off: " + reason, MessageTypeDefOf.RejectInput, false);
        }

        private void Apply(FinishedTurn turn)
        {
            if (turn.LoadId != loadId)
            {
                Log.Message("[ColonyAgents] dropped an overseer answer that belongs to an earlier game");
                return;
            }
            string? dropReason = control.WhyDrop(turn.Handovers);
            if (dropReason != null)
            {
                DropReply(turn, dropReason);
                return;
            }
            ModelReply reply = RequestRules.ReadReply(turn.Result);
            RequestOutcome outcome = RequestRules.Outcome(turn.Result.Status, reply);
            if (outcome == RequestOutcome.Answered)
                outcomes.Forget(turn.EndedOrders);
            string retryNote = PlanNextTry(outcome, turn.Result.Status);

            Map? map = Find.AnyPlayerHomeMap;
            List<Pawn> colonists = map?.mapPawns.FreeColonistsSpawned.ToList() ?? new List<Pawn>();
            var actions = new List<string>();
            var results = new List<string>();
            var thoughts = new List<string>();
            string thinking = "";
            string modelSaid = "";
            string error = "";
            TokenUsage usage = new TokenUsage(0, 0);

            if (reply is ChoseTool chose)
            {
                thinking = chose.Thinking;
                usage = chose.Usage;
                foreach (ToolCall call in chose.Calls.Take(MostOrdersPerTurn))
                {
                    Riders riders = ToolCallAction.ReadRiders(call);
                    if (riders.Thought.Length > 0)
                        thoughts.Add(riders.Thought);
                    string actionText;
                    ActionResult result;
                    if (!ToolCallAction.TryMake(call, turn.Tools, out ColonistAction? action, out string toolError))
                    {
                        actionText = call.Name + " " + call.ArgumentsJson;
                        result = new Refused(toolError);
                    }
                    else
                    {
                        actionText = action.Line;
                        result = map == null || colonists.Count == 0
                            ? new Refused("there is no colony to order now")
                            : GiveOrder(map, colonists, action);
                    }
                    orders.Add(new DecisionNote(actionText, result));
                    actions.Add(actionText);
                    results.Add(ActionText.FormatResult(result));
                }
            }
            else if (reply is SaidOnly said)
            {
                modelSaid = said.Text;
                thinking = said.Thinking;
                usage = said.Usage;
                results.Add("no orders: the model answered with text and no tool call");
            }
            else
            {
                error = ((ReplyFailed)reply).Reason;
                results.Add("no orders: " + error + retryNote);
            }

            var turnRiders = new Riders(string.Join(" / ", thoughts), "", "");
            var decision = new MindDecision(turn.Tick, Name, turn.Prompt, turn.Settings.Model, thinking, modelSaid, string.Join("; ", actions), string.Join(" | ", results), turn.Result.LatencyMs, usage, error, turnRiders);
            MindsLog.Write(MindLogLine.Build(decision));
            for (int index = 0; index < results.Count; index++)
                Log.Message("[ColonyAgents] Overseer: " + (index < actions.Count ? actions[index] + " -> " : "") + results[index]);
        }

        private void DropReply(FinishedTurn turn, string reason)
        {
            schedule.Dropped();
            orders.Add(OverseerControl.DroppedReplyNote(reason));
            var decision = new MindDecision(turn.Tick, Name, turn.Prompt, turn.Settings.Model, "", "", "", "dropped: " + reason, turn.Result.LatencyMs, new TokenUsage(0, 0), "", new Riders("", "", ""));
            MindsLog.Write(MindLogLine.Build(decision));
            Log.Message("[ColonyAgents] Overseer: dropped a reply because " + reason);
        }

        private string PlanNextTry(RequestOutcome outcome, int status)
        {
            long now = Environment.TickCount64;
            if (outcome == RequestOutcome.Answered)
            {
                schedule.Answered(Find.TickManager.TicksGame, now);
                return "";
            }
            if (outcome == RequestOutcome.KeyRefused)
            {
                schedule.Dropped();
                Stop("the service refused the key (HTTP " + status + ")");
                return "";
            }
            int waitSeconds = schedule.Failed(now);
            return "; trying again in " + waitSeconds + " s (failure " + schedule.FailuresInARow + " in a row)";
        }
    }
}
