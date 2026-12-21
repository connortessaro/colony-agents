using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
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

        private sealed record FinishedCall(Pawn Pawn, ColonistNow AtCall, int WakeTick, string Prompt, string Model, ModelCallResult Result);

        private sealed record ChosenToolOutcome(string ActionText, ActionResult Result, Riders Riders, bool ChangedSomething, bool StartedJob);

        private readonly ConcurrentQueue<FinishedCall> finished = new ConcurrentQueue<FinishedCall>();
        private readonly HashSet<int> callsInFlight = new HashSet<int>();
        private readonly Dictionary<int, Mind> minds = new Dictionary<int, Mind>();
        private CallsPerDay callsPerDay = new CallsPerDay();
        private SharedProjects projects = new SharedProjects();
        private bool colonySettingsTurnedOn;
        private string stoppedBecause = "";

        public string StoppedBecause => stoppedBecause;

        private bool MindsPlay => ColonyAgentsMod.Settings.PawnMindsPlay && stoppedBecause.Length == 0;

        public Mind? KnownMind(Pawn pawn)
        {
            return minds.TryGetValue(pawn.thingIDNumber, out Mind? mind) ? mind : null;
        }

        public bool AsksTheModelFor(Pawn pawn)
        {
            return callsInFlight.Contains(pawn.thingIDNumber);
        }

        public MindsComponent(Verse.Game game)
        {
        }

        public override void GameComponentUpdate()
        {
            while (finished.TryDequeue(out FinishedCall? call))
                Apply(call);
        }

        public override void GameComponentTick()
        {
            if (!MindsPlay)
                return;
            foreach (Pawn colonist in PawnsFinder.AllMaps_FreeColonists)
                PlayerOrderWatcher.NoteNewOrder(colonist, MindOf(colonist));
            int tick = Find.TickManager.TicksGame;
            if (tick % 60 != 0)
                return;
            ForgetDepartedColonists();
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
                Job? playerOrder = PlayerOrderWatcher.Waiting(pawn, mind.JobOrderedByMindId);
                if (playerOrder != null)
                {
                    HoldForPlayerOrder(pawn, mind, playerOrder, tick, nowMilliseconds);
                    continue;
                }
                bool callInFlight = callsInFlight.Contains(pawn.thingIDNumber);
                WakeWatcher.WakeEarlyIfSomethingHappened(pawn, mind, callInFlight, tick, nowMilliseconds);
                if (!callInFlight && tick >= mind.NextWakeTick && nowMilliseconds >= mind.NextWakeRealMilliseconds)
                    Wake(pawn);
                if (!MindsPlay)
                    return;
            }
        }

        private static void HoldForPlayerOrder(Pawn pawn, Mind mind, Job playerOrder, int tick, long nowMilliseconds)
        {
            bool wakeIsDue = tick >= mind.NextWakeTick && nowMilliseconds >= mind.NextWakeRealMilliseconds;
            if (!wakeIsDue || mind.HeldForPlayerOrderJobId == playerOrder.loadID)
                return;
            mind.HeldForPlayerOrderJobId = playerOrder.loadID;
            Log.Message("[ColonyAgents] " + pawn.Name.ToStringShort + "'s mind waits until the player's order ends: " + PlayerOrderWatcher.Describe(pawn, playerOrder));
        }

        private void ForgetDepartedColonists()
        {
            var colonyMembers = new HashSet<int>(PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Select(pawn => pawn.thingIDNumber));
            foreach (int pawnId in minds.Keys.Where(pawnId => !colonyMembers.Contains(pawnId)).ToList())
            {
                minds.Remove(pawnId);
                Log.Message("[ColonyAgents] " + DepartureOf(pawnId));
            }
        }

        private static string DepartureOf(int pawnId)
        {
            Pawn? pawn = PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead.FirstOrDefault(candidate => candidate.thingIDNumber == pawnId);
            if (pawn == null)
                return "the mind of pawn " + pawnId + " is gone: they are no longer in the game";
            return "the mind of " + pawn.Name.ToStringShort + " (pawn " + pawnId + ") is gone: " + (pawn.Dead ? "they died" : "they left the colony");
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
            return Find.TickManager.TicksGame + pawnId % (PawnWakePacing.BaseWaitSeconds * TicksPerSecond);
        }

        public override void ExposeData()
        {
            List<SavedMind>? saved = null;
            List<SavedProject>? savedProjects = null;
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                ForgetDepartedColonists();
                saved = minds.Select(pair => SavedMind.From(pair.Key, pair.Value)).ToList();
                savedProjects = projects.Placed.Select(SavedProject.From).ToList();
            }
            Scribe_Collections.Look(ref saved, "minds", LookMode.Deep);
            Scribe_Collections.Look(ref savedProjects, "projects", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
                projects = new SharedProjects((savedProjects ?? new List<SavedProject>()).Where(one => one != null).Select(one => one.ToProject()));
            Scribe_Values.Look(ref colonySettingsTurnedOn, "colonySettingsTurnedOn", false);
            Scribe_Values.Look(ref stoppedBecause, "stoppedBecause", "");
            stoppedBecause ??= "";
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
            if (action is SetWorkPriority setWork)
                return WorkSettings.SetPriority(pawn, setWork.WorkType, setWork.Priority);
            if (action is SetSchedule setSchedule)
                return Timetables.Set(pawn, setSchedule);
            if (action is PlaceZone placeZone)
                return Zoning.Place(pawn, placeZone);
            if (action is PlaceBuilding placeBuilding)
                return Construction.Build(pawn, placeBuilding);
            if (action is PlaceRoom placeRoom)
                return Construction.BuildRoom(pawn, placeRoom);
            if (action is PlaceHeater placeHeater)
                return Heating.Place(pawn, placeHeater);
            if (action is AddBill addBill)
                return Bills.Add(pawn, addBill);
            if (action is StartResearch startResearch)
                return Researching.Start(pawn, startResearch);
            Job? playerOrder = PlayerOrderWatcher.Waiting(pawn, MindOf(pawn).JobOrderedByMindId);
            if (playerOrder != null)
                return new Refused(PlayerOrders.Refusal(PlayerOrderWatcher.Describe(pawn, playerOrder)));
            if (action is Undraft)
                return Drafting.Undraft(pawn);
            JobPlan plan = Hands.Plan(pawn, action);
            if (plan is JobRefused refused)
                return new Refused(refused.Reason);
            var ready = (JobReady)plan;
            if (AlreadyDoing(pawn, ready.Job))
            {
                JobMaker.ReturnToPool(ready.Job);
                return new Done(ready.Description);
            }
            if (pawn.Drafted || action.Drafts)
                return TakeOrderedJob(pawn, ready);
            if (pawn.CurJob?.jobGiver is JobGiver_AgentChoice)
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
            Mind mind = MindOf(pawn);
            mind.PendingJob = ready.Job;
            pawn.jobs.CheckForJobOverride();
            if (mind.PendingJob != null)
            {
                mind.PendingJob = null;
                if (RimWorldAnswersAHostile(pawn.CurJob))
                    return TakeOrderedJob(pawn, ready, draft: false);
                JobMaker.ReturnToPool(ready.Job);
                return new Refused("something more urgent comes first: you are " + BusyWith(pawn));
            }
            if (pawn.CurJob != null && pawn.CurJob.JobIsSameAs(pawn, ready.Job))
            {
                pawn.jobs.curDriver?.AddFinishAction(condition => mind.EndRunningJob(JobEnding.Describe(condition.ToString())));
                return new Done(ready.Description);
            }
            return new Refused("the game did not start it: you are " + BusyWith(pawn));
        }

        private static bool RimWorldAnswersAHostile(Job? job)
        {
            return job != null && (job.reactingToMeleeThreat || job.jobGiver is JobGiver_ConfigurableHostilityResponse);
        }

        private ActionResult TakeOrderedJob(Pawn pawn, JobReady ready, bool draft = true)
        {
            bool draftedHere = draft && !pawn.Drafted;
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
            mind.JobOrderedByMindId = ready.Job.loadID;
            pawn.jobs.curDriver?.AddFinishAction(condition => mind.EndRunningJob(JobEnding.Describe(condition.ToString())));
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

        private static bool AlreadyDoing(Pawn pawn, Job job)
        {
            return pawn.CurJob != null && pawn.CurJob.def == job.def && pawn.CurJob.targetA == job.targetA;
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

        private void StopInThisGame(string reason)
        {
            stoppedBecause = reason;
            Log.Message("[ColonyAgents] AI minds stopped in this game: " + reason);
            Messages.Message("Colony Agents AI minds stopped in this game: " + reason, MessageTypeDefOf.RejectInput, false);
            StateFileComponent.WriteNow();
        }

        public void ResumeInThisGame()
        {
            Log.Message("[ColonyAgents] AI minds resumed in this game after: " + stoppedBecause);
            stoppedBecause = "";
            StateFileComponent.WriteNow();
        }

        private void Wake(Pawn pawn)
        {
            Mind mind = MindOf(pawn);
            if (callsInFlight.Contains(pawn.thingIDNumber))
            {
                Log.Message("[ColonyAgents] " + pawn.Name.ToStringShort + " is still waiting for the model");
                return;
            }
            int mostCallsPerColonist = ColonyAgentsMod.Settings.MostCallsPerDay;
            int colonistCount = PawnsFinder.AllMaps_FreeColonists.Count;
            int mostCallsPerDay = CallsPerDay.MostForColony(mostCallsPerColonist, colonistCount);
            if (callsPerDay.LimitReached(Find.TickManager.TicksGame, mostCallsPerDay))
            {
                StopInThisGame("the limit of " + mostCallsPerDay + " model calls per in-game day (" + mostCallsPerColonist + " for each of " + colonistCount + " colonists) was reached on day " + GameTime.DayNumber(Find.TickManager.TicksGame));
                return;
            }
            ModelSettings? settings = ColonyAgentsMod.ReadModelFile(out string problem);
            if (settings == null)
            {
                StopInThisGame(problem);
                return;
            }
            ColonistFacts facts = ColonistReader.Read(pawn, mind.FactsAtLastWake);
            string perception = PerceptionText.Format(facts);
            if (mind.AboutMe.Length == 0)
                mind.AboutMe = IdentityReader.SeedAboutMe(pawn);
            var memory = new MindMemory(mind.AboutMe, mind.PlanNote, mind.Thoughts.All, mind.Failures.Current(Find.TickManager.TicksGame), mind.Recent.Notes)
            {
                Heard = mind.Heard.TakeAll(),
                PlayerOrders = mind.PlayerOrders.Notes,
                OthersProjects = projects.ByOthers(pawn.thingIDNumber, Find.TickManager.TicksGame),
            };
            mind.FactsAtLastWake = WakeWatcher.Read(pawn, mind);
            string userMessage = PawnPrompt.UserMessage(perception, memory);
            string body = ChatRequest.Build(settings, PawnPrompt.ColonistSystem, userMessage);
            int tick = Find.TickManager.TicksGame;
            ColonistNow atCall = ColonistNowReader.Read(pawn, mind.JobOrderedByMindId);
            callsInFlight.Add(pawn.thingIDNumber);
            callsPerDay.Count(tick);
            ModelCall.Start(settings, body, result => finished.Enqueue(new FinishedCall(pawn, atCall, tick, userMessage, settings.Model, result)));
        }

        private void Apply(FinishedCall call)
        {
            Pawn pawn = call.Pawn;
            callsInFlight.Remove(pawn.thingIDNumber);
            string name = pawn.Name.ToStringShort;
            Mind? mind = minds.TryGetValue(pawn.thingIDNumber, out Mind? known) ? known : null;

            ModelReply reply = RequestRules.ReadReply(call.Result);
            var decision = new MindDecision(call.WakeTick, name, call.Prompt, call.Model, "", "", "", "", call.Result.LatencyMs, new TokenUsage(0, 0), "", new Riders("", "", ""));
            bool changedSomething = false;
            bool startedJob = false;
            string? whyDropped = reply is ReplyFailed ? null : StaleReplies.WhyDropped(call.AtCall, ColonistNowReader.Read(pawn, mind?.JobOrderedByMindId));
            if (whyDropped != null)
            {
                string chosen = reply is ChoseTool dropped ? dropped.Calls[0].Name + " " + dropped.Calls[0].ArgumentsJson : "";
                decision = decision with { Action = chosen, Result = "dropped: " + whyDropped };
            }
            else if (reply is ChoseTool chose)
            {
                ChosenToolOutcome outcome = OfferChosenTool(pawn, mind, chose.Calls[0]);
                changedSomething = outcome.ChangedSomething;
                startedJob = outcome.StartedJob;
                decision = decision with { Thinking = chose.Thinking, Usage = chose.Usage, Action = outcome.ActionText, Result = ActionText.FormatResult(outcome.Result), Riders = outcome.Riders };
            }
            else if (reply is SaidOnly said)
            {
                decision = decision with { Thinking = said.Thinking, Usage = said.Usage, ModelSaid = said.Text, Result = "no action: the model answered with text and no tool call" };
            }
            else if (reply is ReplyFailed failed)
            {
                decision = decision with { Error = failed.Reason, Result = "no action: " + failed.Reason };
                if (RequestRules.KeyRefused(call.Result.Status))
                    StopInThisGame("the service refused the key (HTTP " + call.Result.Status + ")");
            }

            if (mind != null)
            {
                mind.UnchangedStreak = changedSomething ? 0 : mind.UnchangedStreak + 1;
                ScheduleNextWake(mind, reply is ReplyFailed ? PawnWakePacing.AfterFailureWaitSeconds : PawnWakePacing.WaitSecondsAfterAnswer(mind.UnchangedStreak));
            }

            MindsLog.Write(MindLogLine.Build(decision));
            mind?.Shown.Add(DecisionHistory.From(decision, startedJob));
            string ridersText = ActionText.FormatRiders(decision.Riders);
            Log.Message("[ColonyAgents] " + name + ": " + (decision.Action.Length > 0 ? decision.Action + " -> " : "") + decision.Result + " (" + decision.LatencyMs + " ms, " + decision.Usage.PromptTokens + "+" + decision.Usage.CompletionTokens + " tokens)" + (ridersText.Length > 0 ? " " + ridersText : ""));
        }

        private ChosenToolOutcome OfferChosenTool(Pawn pawn, Mind? mind, ToolCall call)
        {
            Riders riders = ToolCallAction.ReadRiders(call);
            if (mind != null)
                Remember(mind, riders);
            ToolCallAction.TryMake(call, ToolSets.Pawn, out ColonistAction? action, out string toolError);
            if (pawn.Map != null && riders.Thought.Length > 0 && action is not Say)
                MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, SafeText.Cap(riders.Thought, MostTextCharactersShown), TextShownSeconds);
            string actionText;
            ActionResult result;
            bool changedSomething = false;
            bool startedJob = false;
            if (action == null)
            {
                actionText = call.Name + " " + call.ArgumentsJson;
                result = new Refused(toolError);
            }
            else
            {
                actionText = action.Line;
                if (!MindsPlay)
                    result = new Refused("the AI minds were turned off before this answer came back");
                else
                {
                    result = Offer(pawn, action);
                    if (result is Done && action is ColonyProject)
                        projects.Add(new PlacedProject(pawn.thingIDNumber, pawn.Name.ToStringShort, actionText, Find.TickManager.TicksGame));
                    if (result is Refused refused)
                        mind?.Failures.Remember(actionText, refused.Reason, Find.TickManager.TicksGame);
                    else
                        mind?.Failures.Forget(actionText);
                    changedSomething = result is Done && action is not KeepGoing;
                    startedJob = changedSomething && action.StartsJob;
                }
            }
            mind?.Recent.Add(new DecisionNote(actionText, result, startedJob ? JobEnding.StillRunning : ""));
            return new ChosenToolOutcome(actionText, result, riders, changedSomething, startedJob);
        }

        private static void Remember(Mind mind, Riders riders)
        {
            mind.Thoughts.Add(riders.Thought);
            if (riders.Plan.Length > 0)
                mind.PlanNote = riders.Plan;
            if (riders.AboutMe.Length > 0)
                mind.AboutMe = riders.AboutMe;
        }
    }
}
