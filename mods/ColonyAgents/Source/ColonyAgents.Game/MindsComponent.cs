using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using ColonyAgents.Core;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace ColonyAgents.Game
{
    public class MindsComponent : GameComponent
    {
        private const int TicksPerSecond = 60;
        public const float TextShownSeconds = 6f;
        public const int MostTextCharactersShown = 90;

        private sealed record FinishedCall(int LoadId, int PawnId, int WakeTick, string Prompt, string Model, ModelCallResult Result);

        private sealed record ChosenToolOutcome(string ActionText, string Result, Riders Riders, bool ChangedSomething);

        private static int loadCounter;
        private static readonly ConcurrentQueue<FinishedCall> finished = new ConcurrentQueue<FinishedCall>();
        private static readonly ConcurrentDictionary<int, byte> callsInFlight = new ConcurrentDictionary<int, byte>();

        private readonly Dictionary<int, Mind> minds = new Dictionary<int, Mind>();
        private readonly int loadId = Interlocked.Increment(ref loadCounter);
        private CallsPerDay callsPerDay = new CallsPerDay();
        private bool colonySettingsTurnedOn;

        public MindsComponent(Verse.Game game)
        {
        }

        public static string LogFilePath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "colony-agents", "minds.jsonl");
        }

        public override void GameComponentUpdate()
        {
            while (finished.TryDequeue(out FinishedCall? call))
                Apply(call);
        }

        public override void GameComponentTick()
        {
            int tick = Find.TickManager.TicksGame;
            if (tick % 60 != 0 || !ColonyAgentsMod.Settings.PawnMindsPlay)
                return;
            Allowing.AllowEverything();
            List<Pawn> colonists = PawnsFinder.AllMaps_FreeColonists.ToList();
            if (!colonySettingsTurnedOn && colonists.Count > 0)
            {
                WorkSettings.TurnOnManualPrioritiesAndSelfTend(colonists);
                colonySettingsTurnedOn = true;
            }
            long nowMilliseconds = Environment.TickCount64;
            foreach (Pawn pawn in colonists)
            {
                Mind mind = MindOf(pawn);
                if (!mind.FirstSettingsApplied)
                {
                    WorkSettings.SeedFromPassions(pawn);
                    WorkSettings.AnswerHostilesByFightingIfAble(pawn);
                    mind.FirstSettingsApplied = true;
                }
                if (Hands.CannotActNow(pawn) != null || !pawn.Awake() || pawn.GetLord() != null)
                    continue;
                bool callInFlight = callsInFlight.ContainsKey(pawn.thingIDNumber);
                WakeWatcher.WakeEarlyIfSomethingHappened(pawn, mind, callInFlight, tick, nowMilliseconds);
                if (!callInFlight && tick >= mind.NextWakeTick && nowMilliseconds >= mind.NextWakeRealMilliseconds)
                    Wake(pawn);
                if (!ColonyAgentsMod.Settings.PawnMindsPlay)
                    return;
            }
        }

        private Mind MindOf(Pawn pawn)
        {
            if (!minds.TryGetValue(pawn.thingIDNumber, out Mind? mind))
            {
                mind = new Mind();
                mind.NextWakeTick = FirstWakeTick(pawn.thingIDNumber);
                minds[pawn.thingIDNumber] = mind;
            }
            return mind;
        }

        private static int FirstWakeTick(int pawnId)
        {
            return Find.TickManager.TicksGame + pawnId % (WakePacing.BaseWaitSeconds * TicksPerSecond);
        }

        public override void ExposeData()
        {
            List<SavedMind>? saved = null;
            if (Scribe.mode == LoadSaveMode.Saving)
                saved = minds.Select(pair => SavedMind.From(pair.Key, pair.Value)).ToList();
            Scribe_Collections.Look(ref saved, "minds", LookMode.Deep);
            Scribe_Values.Look(ref colonySettingsTurnedOn, "colonySettingsTurnedOn", false);
            int callsCountedDay = callsPerDay.CountedDay;
            int callsOnCountedDay = callsPerDay.CallsOnCountedDay;
            Scribe_Values.Look(ref callsCountedDay, "callsCountedDay", -1);
            Scribe_Values.Look(ref callsOnCountedDay, "callsOnCountedDay", 0);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
                callsPerDay = new CallsPerDay(callsCountedDay, callsOnCountedDay);
            if (Scribe.mode == LoadSaveMode.LoadingVars && saved != null)
            {
                foreach (SavedMind one in saved.Where(one => one != null))
                    minds[one.PawnId] = one.ToMind();
            }
        }

        public override void LoadedGame()
        {
            foreach (KeyValuePair<int, Mind> pair in minds)
                pair.Value.NextWakeTick = FirstWakeTick(pair.Key);
        }

        public ActionResult Offer(Pawn pawn, ColonistAction action)
        {
            if (action is KeepGoing)
                return new Done("you keep doing what you were doing");
            if (action is Say say)
                return Speech.Say(pawn, say, MindOf);
            if (action is TellOverseer tell)
                return Current.Game.GetComponent<OverseerComponent>().HearFromColonist(pawn.Name.ToStringShort, tell);
            if (action is Undraft)
                return Drafting.Undraft(pawn);
            JobPlan plan = Hands.Plan(pawn, action);
            if (plan is JobRefused refused)
                return new Refused(refused.Reason);
            var ready = (JobReady)plan;
            if (pawn.CurJob != null && pawn.CurJob.JobIsSameAs(pawn, ready.Job))
            {
                JobMaker.ReturnToPool(ready.Job);
                return new Done(ready.Description);
            }
            if (pawn.Drafted || action is Attack)
                return TakeOrderedJob(pawn, ready);
            if (pawn.CurJob?.jobGiver is JobGiver_AgentChoice)
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
            Mind mind = MindOf(pawn);
            mind.PendingJob = ready.Job;
            pawn.jobs.CheckForJobOverride();
            if (mind.PendingJob != null)
            {
                mind.PendingJob = null;
                JobMaker.ReturnToPool(ready.Job);
                return new Refused("something more urgent comes first: you are " + BusyWith(pawn));
            }
            if (pawn.CurJob != null && pawn.CurJob.JobIsSameAs(pawn, ready.Job))
            {
                pawn.jobs.curDriver?.AddFinishAction(condition => mind.Recent.EndRunning(JobEnding.Describe(condition.ToString())));
                return new Done(ready.Description);
            }
            return new Refused("the game did not start it: you are " + BusyWith(pawn));
        }

        private ActionResult TakeOrderedJob(Pawn pawn, JobReady ready)
        {
            bool draftedHere = !pawn.Drafted;
            if (draftedHere && Drafting.Draft(pawn) is Refused cannotDraft)
            {
                JobMaker.ReturnToPool(ready.Job);
                return cannotDraft;
            }
            pawn.jobs.TryTakeOrderedJob(ready.Job, JobTag.Misc);
            if (pawn.CurJob != ready.Job)
            {
                pawn.jobs.ClearQueuedJobs();
                string busy = BusyWith(pawn);
                if (draftedHere)
                    pawn.drafter.Drafted = false;
                return new Refused("the game did not start it: you are " + busy);
            }
            Mind mind = MindOf(pawn);
            pawn.jobs.curDriver?.AddFinishAction(condition => mind.Recent.EndRunning(JobEnding.Describe(condition.ToString())));
            return new Done((draftedHere ? "drafted, " : "") + ready.Description);
        }

        public void HearFromOverseer(Pawn pawn, string text)
        {
            MindOf(pawn).Heard.Add(TellRules.OverseerSpeaker, text);
        }

        public string PlanNoteOf(Pawn pawn)
        {
            return minds.TryGetValue(pawn.thingIDNumber, out Mind? mind) ? mind.PlanNote : "";
        }

        public Job? TakePendingJob(Pawn pawn)
        {
            if (!minds.TryGetValue(pawn.thingIDNumber, out Mind? mind) || mind.PendingJob == null)
                return null;
            Job job = mind.PendingJob;
            mind.PendingJob = null;
            return job;
        }

        private static string BusyWith(Pawn pawn)
        {
            return pawn.jobs.curDriver != null ? pawn.jobs.curDriver.GetReport() : "doing nothing";
        }

        private static void ScheduleNextWake(Mind mind, int waitSeconds)
        {
            mind.NextWakeTick = Find.TickManager.TicksGame + waitSeconds * TicksPerSecond;
            mind.NextWakeRealMilliseconds = Environment.TickCount64 + waitSeconds * 1000L;
        }

        private static Pawn? FindColonist(int pawnId)
        {
            return PawnsFinder.AllMaps_FreeColonists.FirstOrDefault(pawn => pawn.thingIDNumber == pawnId);
        }

        internal static void TurnOff(string reason)
        {
            ColonyAgentsMod.Settings.PawnMindsPlay = false;
            ColonyAgentsMod.Settings.Write();
            Log.Message("[ColonyAgents] AI minds turned off: " + reason);
            Messages.Message("Colony Agents AI minds turned off: " + reason, MessageTypeDefOf.RejectInput, false);
        }

        private void Wake(Pawn pawn)
        {
            Mind mind = MindOf(pawn);
            if (callsInFlight.ContainsKey(pawn.thingIDNumber))
            {
                Log.Message("[ColonyAgents] " + pawn.Name.ToStringShort + " is still waiting for the model");
                return;
            }
            int mostCallsPerColonist = ColonyAgentsMod.Settings.MostCallsPerDay;
            int colonistCount = PawnsFinder.AllMaps_FreeColonists.Count;
            int mostCallsPerDay = CallsPerDay.MostForColony(mostCallsPerColonist, colonistCount);
            if (callsPerDay.LimitReached(Find.TickManager.TicksGame, mostCallsPerDay))
            {
                TurnOff("the limit of " + mostCallsPerDay + " model calls per in-game day (" + mostCallsPerColonist + " for each of " + colonistCount + " colonists) was reached on day " + CallsPerDay.DayNumber(Find.TickManager.TicksGame));
                return;
            }
            ModelSettings? settings = ColonyAgentsMod.ReadModelFile(out string problem);
            if (settings == null)
            {
                TurnOff(problem);
                return;
            }
            ColonistFacts facts = ColonistReader.Read(pawn);
            string perception = PerceptionText.Format(facts);
            if (mind.AboutMe.Length == 0)
                mind.AboutMe = IdentityReader.SeedAboutMe(pawn);
            var memory = new MindMemory(mind.AboutMe, mind.PlanNote, mind.Thoughts.All, mind.Failures.Current(Find.TickManager.TicksGame), mind.Recent.Notes)
            {
                Heard = mind.Heard.TakeAll(),
            };
            mind.FactsAtLastWake = WakeWatcher.Read(pawn, mind);
            string userMessage = Prompts.UserMessage(perception, memory);
            string body = ChatRequest.Build(settings, Prompts.ColonistSystem, userMessage);
            int tick = Find.TickManager.TicksGame;
            int pawnId = pawn.thingIDNumber;
            callsInFlight[pawnId] = 0;
            callsPerDay.Count(tick);
            int callLoadId = loadId;
            ModelCall.Start(settings, body, result => finished.Enqueue(new FinishedCall(callLoadId, pawnId, tick, userMessage, settings.Model, result)));
        }

        private void Apply(FinishedCall call)
        {
            callsInFlight.TryRemove(call.PawnId, out _);
            if (call.LoadId != loadId)
            {
                Log.Message("[ColonyAgents] dropped an answer that belongs to an earlier game");
                return;
            }
            Pawn? pawn = FindColonist(call.PawnId);
            string name = pawn != null ? pawn.Name.ToStringShort : "colonist " + call.PawnId;
            Mind? mind = minds.TryGetValue(call.PawnId, out Mind? known) ? known : null;

            ModelReply reply = ReadReply(call.Result);
            var decision = new MindDecision(call.WakeTick, name, call.Prompt, call.Model, "", "", "", "", call.Result.LatencyMs, new TokenUsage(0, 0), "", new Riders("", "", ""));
            bool changedSomething = false;
            if (reply is ChoseTool chose)
            {
                ChosenToolOutcome outcome = OfferChosenTool(pawn, mind, chose.Calls[0]);
                changedSomething = outcome.ChangedSomething;
                decision = decision with { Thinking = chose.Thinking, Usage = chose.Usage, Action = outcome.ActionText, Result = outcome.Result, Riders = outcome.Riders };
            }
            else if (reply is SaidOnly said)
            {
                decision = decision with { Thinking = said.Thinking, Usage = said.Usage, ModelSaid = said.Text, Result = "no action: the model answered with text and no tool call" };
            }
            else if (reply is ReplyFailed failed)
            {
                decision = decision with { Error = failed.Reason, Result = "no action: " + failed.Reason };
                if (RequestRules.KeyRefused(call.Result.Status))
                    TurnOff("the service refused the key (HTTP " + call.Result.Status + ")");
            }

            if (mind != null)
            {
                mind.UnchangedStreak = changedSomething ? 0 : mind.UnchangedStreak + 1;
                ScheduleNextWake(mind, reply is ReplyFailed ? WakePacing.AfterFailureWaitSeconds : WakePacing.WaitSecondsAfterAnswer(mind.UnchangedStreak));
            }

            WriteLog(MindLogLine.Build(decision));
            string ridersText = ActionText.FormatRiders(decision.Riders);
            Log.Message("[ColonyAgents] " + name + ": " + (decision.Action.Length > 0 ? decision.Action + " -> " : "") + decision.Result + " (" + decision.LatencyMs + " ms, " + decision.Usage.PromptTokens + "+" + decision.Usage.CompletionTokens + " tokens)" + (ridersText.Length > 0 ? " " + ridersText : ""));
        }

        private ChosenToolOutcome OfferChosenTool(Pawn? pawn, Mind? mind, ToolCall call)
        {
            Riders riders = ToolCallAction.ReadRiders(call);
            if (mind != null)
                Remember(mind, riders);
            ToolCallAction.TryMake(call, ToolSets.Pawn, out ColonistAction? action, out string toolError);
            if (pawn?.Map != null && riders.Thought.Length > 0 && action is not Say)
                MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, SafeText.Cap(riders.Thought, MostTextCharactersShown), TextShownSeconds);
            string actionText;
            string result;
            bool changedSomething = false;
            bool startedJob = false;
            if (action == null)
            {
                actionText = call.Name + " " + call.ArgumentsJson;
                result = "Refused: " + toolError;
            }
            else
            {
                actionText = action.Line;
                if (pawn == null)
                    result = "Refused: the colonist is gone";
                else if (!ColonyAgentsMod.Settings.PawnMindsPlay)
                    result = "Refused: the AI minds were turned off before this answer came back";
                else
                {
                    ActionResult outcome = Offer(pawn, action);
                    if (outcome is Refused refused)
                        mind?.Failures.Remember(actionText, refused.Reason, Find.TickManager.TicksGame);
                    else
                        mind?.Failures.Forget(actionText);
                    changedSomething = outcome is Done && action is not KeepGoing;
                    startedJob = changedSomething && action.StartsJob;
                    result = ActionText.FormatResult(outcome);
                }
            }
            mind?.Recent.Add(new DecisionNote(actionText, result, startedJob ? JobEnding.StillRunning : ""));
            return new ChosenToolOutcome(actionText, result, riders, changedSomething);
        }

        private static void Remember(Mind mind, Riders riders)
        {
            mind.Thoughts.Add(riders.Thought);
            if (riders.Plan.Length > 0)
                mind.PlanNote = riders.Plan;
            if (riders.AboutMe.Length > 0)
                mind.AboutMe = riders.AboutMe;
        }

        internal static ModelReply ReadReply(ModelCallResult result)
        {
            if (result.TransportError.Length > 0)
                return new ReplyFailed("the call failed: " + result.TransportError);
            ModelReply reply = ModelReplyParser.Parse(result.Body);
            if (reply is ReplyFailed failed && result.Status != 200)
                return new ReplyFailed("HTTP " + result.Status + ": " + failed.Reason);
            return reply;
        }

        internal static void WriteLog(string line)
        {
            try
            {
                string path = LogFilePath();
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.AppendAllText(path, line + "\n");
            }
            catch (Exception error)
            {
                Log.Message("[ColonyAgents] cannot write the minds log: " + error.Message);
            }
        }
    }
}
