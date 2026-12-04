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
    public class OverseerComponent : GameComponent
    {
        public const string Name = "Overseer";
        private const int TicksBetweenTurns = 7500;
        private const long LeastRealMillisecondsBetweenTurns = 10000;
        private const int MostOrdersPerTurn = 8;
        private const int MostOrdersRemembered = 16;
        private const int SoilPatchesShown = 2;
        private const int TicksPerDay = 60000;

        private sealed record FinishedTurn(int LoadId, int Tick, string Prompt, ModelSettings Settings, ModelCallResult Result);

        private static int loadCounter;
        private static readonly ConcurrentQueue<FinishedTurn> finished = new ConcurrentQueue<FinishedTurn>();

        private readonly int loadId = Interlocked.Increment(ref loadCounter);
        private readonly RecentDecisions orders = new RecentDecisions(MostOrdersRemembered);
        private readonly RaidWatch raidWatch = new RaidWatch();
        internal readonly HashSet<int> Defenders = new HashSet<int>();
        private string planNote = "";
        private bool turnInFlight;
        private int nextTurnTick;
        private long nextTurnRealMilliseconds;

        public OverseerComponent(Verse.Game game)
        {
        }

        public override void GameComponentUpdate()
        {
            while (finished.TryDequeue(out FinishedTurn? turn))
                Apply(turn);
        }

        public override void GameComponentTick()
        {
            int tick = Find.TickManager.TicksGame;
            if (tick % 60 != 0)
                return;
            WatchForRaids();
            if (!ColonyAgentsMod.Settings.AgentsPlay)
                return;
            if (!raidWatch.TurnIsDue(turnInFlight, tick, nextTurnTick, Environment.TickCount64, nextTurnRealMilliseconds))
                return;
            TakeTurn(tick);
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref planNote, "overseerPlanNote", "");
            planNote ??= "";
            List<int>? defenderIds = Defenders.ToList();
            Scribe_Collections.Look(ref defenderIds, "overseerDefenders", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                Defenders.Clear();
                if (defenderIds != null)
                    Defenders.UnionWith(defenderIds);
            }
        }

        private void WatchForRaids()
        {
            Map? map = Find.AnyPlayerHomeMap;
            if (map == null)
                return;
            int hostiles = Defense.ActiveHostiles(map).Count;
            if (raidWatch.See(hostiles) == RaidChange.Began)
                Log.Message("[ColonyAgents] Overseer wakes early: " + hostiles + " hostile(s) on the home map");
            if (!DefendRules.ShouldStandDown(hostiles, Defense.DraftedDefenders(map, Defenders).Count))
                return;
            string result = ActionText.FormatResult(Defense.StandDown(map, Defenders));
            orders.Add(new DecisionNote("stand_down (automatic: no hostile is left)", result));
            Log.Message("[ColonyAgents] Overseer: no hostile is left -> stand_down -> " + result);
        }

        private void TakeTurn(int tick)
        {
            Map? map = Find.AnyPlayerHomeMap;
            if (map == null)
                return;
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned.ToList();
            if (colonists.Count == 0)
                return;
            ModelSettings? settings = MindsComponent.LoadSettings();
            if (settings == null)
                return;
            IntVec3 center = Center(colonists);
            var facts = new OverseerFacts(
                colonists.Select(Overseen).ToList(),
                ColonyReader.Read(colonists[0]),
                center.x,
                center.z)
            {
                FoodNutrition = FoodOnMap(map),
                FoodNutritionPerDay = colonists.Sum(DailyFood),
                Soil = Farming.BestSoil(map, center, SoilPatchesShown),
                Hostiles = Defense.Overseen(map),
                Defenders = Defense.DraftedDefenders(map, Defenders).Select(pawn => pawn.Name.ToStringShort).ToList(),
                EnclosedRooms = Shelter.EnclosedRooms(map),
                Weapons = Arming.LooseWeapons(map, center),
            };
            string message = OverseerText.UserMessage(facts, new OverseerMemory(planNote, orders.Notes));
            string body = ChatRequest.BuildWithTools(settings, OverseerText.System, message, ActionTools.BuildOverseer());
            turnInFlight = true;
            raidWatch.TurnTaken();
            int turnLoadId = loadId;
            ModelCall.Start(settings, body, result => finished.Enqueue(new FinishedTurn(turnLoadId, tick, message, settings, result)));
        }

        private void Apply(FinishedTurn turn)
        {
            if (turn.LoadId != loadId)
            {
                Log.Message("[ColonyAgents] dropped an overseer answer that belongs to an earlier game");
                return;
            }
            turnInFlight = false;
            nextTurnTick = Find.TickManager.TicksGame + TicksBetweenTurns;
            nextTurnRealMilliseconds = Environment.TickCount64 + LeastRealMillisecondsBetweenTurns;

            Map? map = Find.AnyPlayerHomeMap;
            List<Pawn> colonists = map?.mapPawns.FreeColonistsSpawned.ToList() ?? new List<Pawn>();
            ModelReply reply = MindsComponent.ReadReply(turn.Result);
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
                    if (riders.Plan.Length > 0)
                        planNote = riders.Plan;
                    string actionText;
                    string result;
                    if (!ToolCallAction.TryMake(call, ActionTools.OverseerNames(), out ColonistAction? action, out string toolError))
                    {
                        actionText = call.Name + " " + call.ArgumentsJson;
                        result = "Refused: " + toolError;
                    }
                    else
                    {
                        actionText = action.Line;
                        result = map == null || colonists.Count == 0 || !ColonyAgentsMod.Settings.AgentsPlay
                            ? "Refused: there is no colony to order now"
                            : ActionText.FormatResult(Order(map, colonists, action));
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
                results.Add("no orders: " + error);
            }

            var turnRiders = new Riders(string.Join(" / ", thoughts), planNote, "");
            var decision = new MindDecision(turn.Tick, Name, turn.Prompt, turn.Settings.Model, thinking, modelSaid, string.Join("; ", actions), string.Join(" | ", results), turn.Result.LatencyMs, usage, error, turnRiders);
            MindsComponent.WriteLog(MindLogLine.Build(decision));
            for (int index = 0; index < results.Count; index++)
                Log.Message("[ColonyAgents] Overseer: " + (index < actions.Count ? actions[index] + " -> " : "") + results[index]);
        }

        internal static ActionResult Order(Map map, List<Pawn> colonists, ColonistAction action)
        {
            switch (action)
            {
                case Wait:
                    return new Done("no new orders");
                case StartFarm:
                    return Farming.StartFarmNear(map, Center(colonists));
                case SetColonistWork setWork:
                    return SetWork(colonists, setWork);
                case ArmColonist arm:
                    return Arming.Arm(colonists, arm);
                case PlaceZone zone:
                    return ByFirstAbleColonist(colonists, actor => Placing.MakeZone(actor, zone));
                case PlaceBuilding building:
                    return ByFirstAbleColonist(colonists, actor => Placing.Build(actor, building));
                case PlaceRoom room:
                    return RoomPlacing.Build(map, room);
                case Designate designate:
                    return ByFirstAbleColonist(colonists, actor => Designations.Mark(actor, designate));
                case QueueBill bill:
                    return ByFirstAbleColonist(colonists, actor => Bills.Queue(actor, bill));
                case StopBill stop:
                    return Bills.Stop(map, Center(colonists), stop);
                case DefendCell defend:
                    return Defense.Defend(map, colonists, defend, Current.Game.GetComponent<OverseerComponent>().Defenders);
                case StandDown:
                    return Defense.StandDown(map, Current.Game.GetComponent<OverseerComponent>().Defenders);
                default:
                    return new Refused("the overseer cannot order " + action.Line);
            }
        }

        private static ActionResult SetWork(List<Pawn> colonists, SetColonistWork setWork)
        {
            Pawn? colonist = colonists.FirstOrDefault(each => NameMatching.Same(setWork.Colonist, each.Name.ToStringShort));
            if (colonist == null)
                return new Refused("there is no colonist named " + setWork.Colonist + ". Colonists: " + string.Join(", ", colonists.Select(each => each.Name.ToStringShort)));
            return WorkSettings.SetPriority(colonist, setWork.WorkType, setWork.Priority);
        }

        private static ActionResult ByFirstAbleColonist(List<Pawn> colonists, Func<Pawn, ActionResult> order)
        {
            ActionResult? firstRefusal = null;
            foreach (Pawn actor in colonists.Where(each => Hands.CannotActNow(each) == null))
            {
                ActionResult result = order(actor);
                if (result is Done)
                    return result;
                firstRefusal ??= result;
            }
            return firstRefusal ?? new Refused("no colonist can act now");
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
            };
        }

        private static double FoodOnMap(Map map)
        {
            return map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver)
                .Where(thing => thing.def.CountAsResource && thing.def.IsNutritionGivingIngestible && thing.def.ingestible.HumanEdible && !thing.Position.Fogged(map))
                .Sum(thing => thing.GetStatValue(StatDefOf.Nutrition) * thing.stackCount);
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

        private static IntVec3 Center(List<Pawn> colonists)
        {
            return new IntVec3((int)Math.Round(colonists.Average(each => each.Position.x)), 0, (int)Math.Round(colonists.Average(each => each.Position.z)));
        }
    }
}
