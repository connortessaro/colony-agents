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

        private sealed record FinishedCall(int LoadId, int PawnId, int WakeTick, string Prompt, ModelCallResult Result, IReadOnlyList<string>? OfferedNames);

        private static readonly CallsPerDay callsPerDay = new CallsPerDay();
        private static int loadCounter;
        private static readonly ConcurrentQueue<FinishedCall> finished = new ConcurrentQueue<FinishedCall>();
        private static readonly ConcurrentDictionary<int, byte> callsInFlight = new ConcurrentDictionary<int, byte>();

        private readonly Dictionary<int, Mind> minds = new Dictionary<int, Mind>();
        private readonly int loadId = Interlocked.Increment(ref loadCounter);
        private ModelSettings? settings;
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
            if (tick % 60 != 0 || !ColonyAgentsMod.Settings.AgentsPlay)
                return;
            List<Pawn> colonists = PawnsFinder.AllMaps_FreeColonists.ToList();
            if (!colonySettingsTurnedOn && colonists.Count > 0)
            {
                WorkSettings.TurnOnManualPrioritiesAndSelfTend(colonists);
                colonySettingsTurnedOn = true;
            }
            long nowMilliseconds = Environment.TickCount64;
            bool anyNewlySeeded = false;
            foreach (Pawn pawn in colonists)
            {
                Mind mind = MindOf(pawn);
                if (!mind.WorkPrioritiesSeeded)
                {
                    WorkSettings.SeedFromPassions(pawn);
                    mind.WorkPrioritiesSeeded = true;
                    anyNewlySeeded = true;
                }
            }
            if (anyNewlySeeded)
                WorkSettings.CoverFoodWork(colonists);
            foreach (Pawn pawn in colonists)
            {
                Mind mind = MindOf(pawn);
                if (Hands.CannotActNow(pawn) != null || !pawn.Awake() || pawn.GetLord() != null)
                    continue;
                bool callInFlight = callsInFlight.ContainsKey(pawn.thingIDNumber);
                WakeWatcher.WakeEarlyIfSomethingHappened(pawn, mind, callInFlight, tick, nowMilliseconds);
                if (!callInFlight && tick >= mind.NextWakeTick && nowMilliseconds >= mind.NextWakeRealMilliseconds)
                    Wake(pawn);
                if (!ColonyAgentsMod.Settings.AgentsPlay)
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
            if (action is Designate designate)
                return Designations.Mark(pawn, designate);
            if (action is Draft)
                return Drafting.Draft(pawn);
            if (action is Undraft)
                return Drafting.Undraft(pawn);
            if (action is PlaceBuilding placeBuilding)
                return Placing.Build(pawn, placeBuilding);
            if (action is PlaceZone placeZone)
                return Placing.MakeZone(pawn, placeZone);
            if (action is QueueBill queueBill)
                return Bills.Queue(pawn, queueBill);
            if (action is SetWorkPriority setWorkPriority)
                return WorkSettings.SetPriority(pawn, setWorkPriority);
            if (action is Allow allow)
                return Allowing.Allow(pawn, allow);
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

        private static void TurnOff(string reason)
        {
            ColonyAgentsMod.Settings.AgentsPlay = false;
            ColonyAgentsMod.Settings.Write();
            Log.Message("[ColonyAgents] turned off: " + reason);
            Messages.Message("Colony Agents turned off: " + reason, MessageTypeDefOf.RejectInput, false);
        }

        private ModelSettings? LoadSettings()
        {
            string path = ColonyAgentsMod.ConfFilePath();
            if (!File.Exists(path))
            {
                TurnOff("no model file at " + path);
                return null;
            }
            ModelSettings loaded = ModelSettings.Parse(File.ReadAllLines(path));
            if (loaded.Problem != null)
            {
                TurnOff("the model file is not usable: " + loaded.Problem);
                return null;
            }
            return loaded;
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
            settings = LoadSettings();
            if (settings == null)
                return;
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
            bool filterTools = ColonyAgentsMod.Settings.FilterToolsByWhatWorksNow;
            IReadOnlyList<string>? offeredNames = filterTools ? OfferedTools.Names(facts, facts.Colony) : null;
            string body = ChatRequest.Build(settings, Prompts.ColonistSystem, userMessage, ColonyAgentsMod.Settings.PersonalActionsOnly, offeredNames, filterTools);
            int tick = Find.TickManager.TicksGame;
            int pawnId = pawn.thingIDNumber;
            callsInFlight[pawnId] = 0;
            callsPerDay.Count(tick);
            int callLoadId = loadId;
            ModelCall.Start(settings, body, result => finished.Enqueue(new FinishedCall(callLoadId, pawnId, tick, userMessage, result, offeredNames)));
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
            string thinking = "";
            string modelSaid = "";
            string actionText = "";
            Riders riders = new Riders("", "", "");
            string result;
            string error = "";
            bool changedSomething = false;
            bool startedJob = false;
            bool failed = false;
            TokenUsage usage = new TokenUsage(0, 0);

            if (reply is ChoseTool chose)
            {
                thinking = chose.Thinking;
                usage = chose.Usage;
                riders = ToolCallAction.ReadRiders(chose.Call);
                if (mind != null)
                    Remember(mind, riders);
                ToolCallAction.TryMake(chose.Call, out ColonistAction? action, out string toolError, ColonyAgentsMod.Settings.PersonalActionsOnly, call.OfferedNames);
                if (pawn?.Map != null && riders.Thought.Length > 0 && action is not Say)
                    MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, SafeText.Cap(riders.Thought, MostTextCharactersShown), TextShownSeconds);
                if (action == null)
                {
                    actionText = chose.Call.Name + " " + chose.Call.ArgumentsJson;
                    result = "Refused: " + toolError;
                }
                else
                {
                    actionText = ActionText.Format(action);
                    if (pawn == null)
                        result = "Refused: the colonist is gone";
                    else if (!ColonyAgentsMod.Settings.AgentsPlay)
                        result = "Refused: Colony Agents was turned off before this answer came back";
                    else
                    {
                        ActionResult outcome = Offer(pawn, action);
                        if (outcome is Refused refused)
                            mind?.Failures.Remember(actionText, refused.Reason, Find.TickManager.TicksGame);
                        else
                            mind?.Failures.Forget(actionText);
                        changedSomething = outcome is Done && action is not KeepGoing;
                        startedJob = changedSomething && action is not (Designate or PlaceBuilding or PlaceZone or QueueBill or SetWorkPriority or Draft or Undraft or Say or Allow);
                        result = ActionText.FormatResult(outcome);
                    }
                }
                mind?.Recent.Add(new DecisionNote(actionText, result, startedJob ? JobEnding.StillRunning : ""));
            }
            else if (reply is SaidOnly said)
            {
                modelSaid = said.Text;
                thinking = said.Thinking;
                usage = said.Usage;
                result = "no action: the model answered with text and no tool call";
            }
            else
            {
                error = ((ReplyFailed)reply).Reason;
                result = "no action: " + error;
                failed = true;
                if (call.Result.Status == 401 || call.Result.Status == 403)
                    TurnOff("the service refused the key (HTTP " + call.Result.Status + ")");
            }

            if (mind != null)
            {
                mind.UnchangedStreak = changedSomething ? 0 : mind.UnchangedStreak + 1;
                ScheduleNextWake(mind, failed ? WakePacing.AfterFailureWaitSeconds : WakePacing.WaitSecondsAfterAnswer(mind.UnchangedStreak));
            }

            var decision = new MindDecision(call.WakeTick, name, call.Prompt, settings != null ? settings.Model : "", thinking, modelSaid, actionText, result, call.Result.LatencyMs, usage, error, riders);
            WriteLog(MindLogLine.Build(decision));
            string ridersText = ActionText.FormatRiders(riders);
            Log.Message("[ColonyAgents] " + name + ": " + (actionText.Length > 0 ? actionText + " -> " : "") + result + " (" + call.Result.LatencyMs + " ms, " + usage.PromptTokens + "+" + usage.CompletionTokens + " tokens)" + (ridersText.Length > 0 ? " " + ridersText : ""));
        }

        private static void Remember(Mind mind, Riders riders)
        {
            mind.Thoughts.Add(riders.Thought);
            if (riders.Plan.Length > 0)
                mind.PlanNote = riders.Plan;
            if (riders.AboutMe.Length > 0)
                mind.AboutMe = riders.AboutMe;
        }

        private static ModelReply ReadReply(ModelCallResult result)
        {
            if (result.TransportError.Length > 0)
                return new ReplyFailed("the call failed: " + result.TransportError);
            ModelReply reply = ModelReplyParser.Parse(result.Body);
            if (reply is ReplyFailed failed && result.Status != 200)
                return new ReplyFailed("HTTP " + result.Status + ": " + failed.Reason);
            return reply;
        }

        private static void WriteLog(string line)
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
