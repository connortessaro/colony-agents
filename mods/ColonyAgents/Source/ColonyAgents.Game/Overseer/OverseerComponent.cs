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
        private const long LeastRealMillisecondsBetweenTurns = 10000;
        private const int MostOrdersPerTurn = 8;
        private const int MostOrdersRemembered = 16;
        private const int SoilPatchesShown = 2;
        private const int TicksPerDay = 60000;

        private sealed record FinishedTurn(int LoadId, int Handovers, int Tick, string Prompt, IReadOnlyList<OrderTarget> EndedOrders, ModelSettings Settings, ModelCallResult Result);

        private static int loadCounter;
        private static readonly ConcurrentQueue<FinishedTurn> finished = new ConcurrentQueue<FinishedTurn>();

        private readonly int loadId = Interlocked.Increment(ref loadCounter);
        private readonly RecentDecisions orders = new RecentDecisions(MostOrdersRemembered);
        private readonly TroubleWatch troubleWatch = new TroubleWatch();
        private readonly ChoiceWatch choiceWatch = new ChoiceWatch();
        private readonly OwedTurn playPressed = new OwedTurn();
        private readonly ResearchPace researchPace = new ResearchPace();
        internal readonly HashSet<int> Defenders = new HashSet<int>();
        private bool turnInFlight;
        private int failuresInARow;
        private int lastTurnTick = -OverseerTurn.TicksBetweenTurns;
        private bool hostilesOnMap;
        private long nextTurnRealMilliseconds;
        private OverseerControl control = new OverseerControl(OverseerMode.Off, 0);

        public OverseerComponent(Verse.Game game)
        {
        }

        internal bool Plays => control.Plays;

        internal StatusView Status()
        {
            int ticksUntilTimedTurn = OverseerTurn.NextTimedTurnTick(lastTurnTick, hostilesOnMap) - Find.TickManager.TicksGame;
            return OverseerStatus.Read(control, turnInFlight, failuresInARow, nextTurnRealMilliseconds - Environment.TickCount64, ticksUntilTimedTurn);
        }

        internal void PressPlay()
        {
            control = control.Hand(OverseerMode.Play);
            failuresInARow = 0;
            nextTurnRealMilliseconds = 0;
            Defenders.Clear();
            playPressed.Owe();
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
            if (!OverseerTurn.IsDueWhilePaused(ChoiceLetters.WindowHoldsTheGame(), turnInFlight, Environment.TickCount64, nextTurnRealMilliseconds))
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
            if (!OverseerTurn.IsDue(playPressed.IsOwed || troubleWatch.TurnOwed || choiceWatch.TurnOwed || messagesFromColonists.TurnOwed, turnInFlight, tick, OverseerTurn.NextTimedTurnTick(lastTurnTick, hostilesOnMap), Environment.TickCount64, nextTurnRealMilliseconds))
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
            hostilesOnMap = hostiles > 0;
            IReadOnlyList<Trouble> begun = troubleWatch.See(TroubleRules.Find(TroubleReader.Read(map, hostiles)));
            if (begun.Count > 0)
                Log.Message("[ColonyAgents] Overseer wakes early: " + string.Join("; ", begun.Select(trouble => trouble.Cause)));
            if (!DefendRules.ShouldStandDown(hostiles, Defense.DraftedDefenders(map, Defenders).Count, control.Plays))
                return;
            string result = ActionText.FormatResult(Defense.StandDown(map, Defenders));
            orders.Add(new DecisionNote("stand_down (automatic: no hostile is left)", result));
            Log.Message("[ColonyAgents] Overseer: no hostile is left -> stand_down -> " + result);
        }

        private void WatchForChoices()
        {
            if (choiceWatch.See(ChoiceLetters.OpenNumbers()))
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
            IntVec3 center = Center(colonists);
            List<Pawn> prisoners = map.mapPawns.PrisonersOfColonySpawned;
            List<Pawn> animalsEatingStoredFood = AnimalsEatingStoredFood(map);
            var facts = new OverseerFacts(
                colonists.Select(Overseen).ToList(),
                ColonyReader.Read(colonists[0]),
                center.x,
                center.z)
            {
                FoodNutrition = FoodOnMap(map),
                FoodNutritionPerDay = colonists.Concat(prisoners).Concat(animalsEatingStoredFood).Sum(DailyFood),
                PrisonersEating = prisoners.Count,
                AnimalsEatingStoredFood = animalsEatingStoredFood.Count,
                Soil = Farming.BestSoil(map, center, SoilPatchesShown),
                Hostiles = Defense.Overseen(map),
                Defenders = Defense.DraftedDefenders(map, Defenders).Select(pawn => pawn.Name.ToStringShort).ToList(),
                Defenses = DefensesReader.Read(map),
                EnclosedRooms = Shelter.EnclosedRooms(map),
                Weapons = Arming.LooseWeapons(map, center),
                Events = ChoiceLetters.OpenEvents(),
                RecentLetters = ChoiceLetters.RecentLetters(),
                CanBuild = Buildables.CanBuildNow(map),
                StuffOnMap = Buildables.StuffOnMap(map),
                Troubles = troubleWatch.Active,
                Medicine = MedicalCare.MedicineOnMap(map),
                Beds = MedicalCare.Beds(map),
                Research = Researching.Read(map, colonists, researchPace),
                PowerNets = PowerLines.Nets(map),
                Unpowered = PowerLines.Unpowered(map),
                Temperatures = RoomTemperatures.Read(map, colonists),
                Routines = Routines.Read(map, colonists),
                Clothing = Clothing.Read(colonists),
                Prison = Prisons.Read(map, center),
                Moods = MoodReader.Read(map, colonists),
                Animals = Animals.Read(map, center),
                Traders = Trading.Read(map, colonists),
            };
            OrderProgressReport progress = outcomes.Update(order => OrderProgressReader.Read(map, order.Target), tick);
            string message = OverseerText.UserMessage(facts, Memory(orders.Notes, progress.Lines));
            bool pawnMindsPlay = ColonyAgentsMod.Settings.PawnMindsPlay;
            string body = ChatRequest.BuildWithTools(settings, OverseerText.SystemFor(pawnMindsPlay), message, ToolSets.ForOverseer(pawnMindsPlay).Schema());
            Log.Message("[ColonyAgents] Overseer asks the model (" + WakeReason() + ")");
            turnInFlight = true;
            MarkEarlyTurnsTaken();
            int turnLoadId = loadId;
            int turnHandovers = control.Handovers;
            ModelCall.Start(settings, body, result => finished.Enqueue(new FinishedTurn(turnLoadId, turnHandovers, tick, message, progress.Ended, settings, result)));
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
            turnInFlight = false;
            ModelReply reply = MindsComponent.ReadReply(turn.Result);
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
                    string result;
                    if (!ToolCallAction.TryMake(call, ToolSets.ForOverseer(ColonyAgentsMod.Settings.PawnMindsPlay), out ColonistAction? action, out string toolError))
                    {
                        actionText = call.Name + " " + call.ArgumentsJson;
                        result = "Refused: " + toolError;
                    }
                    else
                    {
                        actionText = action.Line;
                        result = map == null || colonists.Count == 0
                            ? "Refused: there is no colony to order now"
                            : ActionText.FormatResult(GiveOrder(map, colonists, action));
                    }
                    orders.Add(new DecisionNote(actionText, result));
                    actions.Add(actionText);
                    results.Add(result);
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
            MindsComponent.WriteLog(MindLogLine.Build(decision));
            for (int index = 0; index < results.Count; index++)
                Log.Message("[ColonyAgents] Overseer: " + (index < actions.Count ? actions[index] + " -> " : "") + results[index]);
        }

        private string WakeReason()
        {
            if (playPressed.IsOwed)
                return "the player pressed Play";
            if (troubleWatch.TurnOwed)
                return "trouble began";
            if (choiceWatch.TurnOwed)
                return "an event waits for an answer";
            if (messagesFromColonists.TurnOwed)
                return "a colonist sent something urgent";
            return "timed turn";
        }

        private void DropReply(FinishedTurn turn, string reason)
        {
            turnInFlight = false;
            OweEarlyTurnsAgain();
            orders.Add(OverseerControl.DroppedReplyNote(reason));
            var decision = new MindDecision(turn.Tick, Name, turn.Prompt, turn.Settings.Model, "", "", "", "dropped: " + reason, turn.Result.LatencyMs, new TokenUsage(0, 0), "", new Riders("", "", ""));
            MindsComponent.WriteLog(MindLogLine.Build(decision));
            Log.Message("[ColonyAgents] Overseer: dropped a reply because " + reason);
        }

        private string PlanNextTry(RequestOutcome outcome, int status)
        {
            long now = Environment.TickCount64;
            if (outcome == RequestOutcome.Answered)
            {
                failuresInARow = 0;
                lastTurnTick = Find.TickManager.TicksGame;
                nextTurnRealMilliseconds = now + LeastRealMillisecondsBetweenTurns;
                return "";
            }
            OweEarlyTurnsAgain();
            if (outcome == RequestOutcome.KeyRefused)
            {
                Stop("the service refused the key (HTTP " + status + ")");
                return "";
            }
            failuresInARow++;
            int waitSeconds = RequestRules.RetryWaitSeconds(failuresInARow);
            nextTurnRealMilliseconds = now + waitSeconds * 1000L;
            return "; trying again in " + waitSeconds + " s (failure " + failuresInARow + " in a row)";
        }

        private void MarkEarlyTurnsTaken()
        {
            playPressed.Taken();
            troubleWatch.TurnTaken();
            choiceWatch.TurnTaken();
            messagesFromColonists.TurnTaken();
        }

        private void OweEarlyTurnsAgain()
        {
            playPressed.Failed();
            troubleWatch.TurnFailed();
            choiceWatch.TurnFailed();
            messagesFromColonists.TurnFailed();
        }

        private static OverseenColonist Overseen(Pawn pawn)
        {
            return new OverseenColonist(
                pawn.Name.ToStringShort,
                pawn.ageTracker.AgeBiologicalYears,
                ColonistReader.JobReport(pawn),
                Percent(pawn.needs?.food?.CurLevelPercentage),
                Percent(pawn.needs?.mood?.CurLevelPercentage),
                BodyReader.HealthPercent(pawn))
            {
                Traits = BodyReader.Traits(pawn),
                Skills = BodyReader.Skills(pawn),
                Work = WorkSettings.Priorities(pawn),
                Weapon = Hands.Weapon(pawn),
                CanDoViolence = !pawn.WorkTagIsDisabled(WorkTags.Violent),
                CanShoot = !pawn.WorkTagIsDisabled(WorkTags.Shooting),
                Downed = pawn.Downed,
                Bed = BodyReader.Bed(pawn),
                Conditions = BodyReader.CareConditions(pawn),
                HoursUntilBleedingOut = BodyReader.HoursUntilBleedingOut(pawn),
                X = pawn.Position.x,
                Z = pawn.Position.z,
                Drafted = pawn.Drafted,
                RoundsLeft = Ammo.RoundsLeft(pawn),
            };
        }

        private static double FoodOnMap(Map map)
        {
            return map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver)
                .Where(thing => thing.def.CountAsResource && thing.def.IsNutritionGivingIngestible && thing.def.ingestible.HumanEdible && !thing.Position.Fogged(map))
                .Sum(thing => thing.GetStatValue(StatDefOf.Nutrition) * thing.stackCount);
        }

        private static List<Pawn> AnimalsEatingStoredFood(Map map)
        {
            return map.mapPawns.SpawnedColonyAnimals.Where(animal => animal.needs?.food != null && !animal.RaceProps.Eats(FoodTypeFlags.Plant)).ToList();
        }

        private static double DailyFood(Pawn pawn)
        {
            Need_Food? food = pawn.needs?.food;
            return food == null ? 0 : food.FoodFallPerTickAssumingCategory(HungerCategory.Fed) * TicksPerDay;
        }

        private static int Percent(float? level)
        {
            return level == null ? 0 : (int)Math.Round(level.Value * 100f, MidpointRounding.AwayFromZero);
        }

        internal static IntVec3 Center(List<Pawn> colonists)
        {
            return new IntVec3((int)Math.Round(colonists.Average(each => each.Position.x)), 0, (int)Math.Round(colonists.Average(each => each.Position.z)));
        }
    }
}
