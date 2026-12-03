using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgentBridge.Core;
using RimWorld;
using Verse;

namespace AgentBridge.Game
{
    // The four phase-1 tools, dispatched on the main thread. The IGame contract
    // lets Core stay free of RimWorld types.
    public class BridgeGame : IGame
    {
        private readonly WorkQueue queue;
        private readonly SelfCheck selfCheck = new SelfCheck();

        public BridgeGame(WorkQueue queue)
        {
            this.queue = queue;
        }

        public ClockSeen ReadClock()
        {
            return Readers.ReadClock();
        }

        public void Run(string tool, Json arguments, Action<ToolResult> answer)
        {
            switch (tool)
            {
                case Tools.ServerInfo:
                    answer(ServerInfoTool());
                    return;
                case Tools.Snapshot:
                    answer(ToolResult.Done(SnapshotReply.ToJson(Readers.ReadSnapshot(), SnapshotReply.SectionNames)));
                    return;
                case Tools.Events:
                    if (Current.Game == null)
                    {
                        answer(ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No game is loaded.", "Load a save first.")));
                        return;
                    }
                    answer(ToolResult.Done(TickWatcher.Current?.EventsReply(arguments)
                        ?? Json.Object(("events", Json.List()), ("lastSeq", 0), ("missed", 0))));
                    return;
                case Tools.MapGrid:
                    answer(MapTools.MapGrid(arguments));
                    return;
                case Tools.FindPath:
                    answer(MapTools.FindPath(arguments));
                    return;
                case Tools.Pawn:
                    answer(Phase2.PawnDetail(arguments, Readers.ReadSnapshot().Colonists));
                    return;
                case Tools.ComparePawns:
                    answer(Phase2.ComparePawns(arguments, Readers.ReadSnapshot().Colonists, Readers.ReadHostileFighters()));
                    return;
                case Tools.FindThings:
                    answer(Phase2.FindThings(arguments));
                    return;
                case Tools.Draft:
                    answer(Phase3.Draft(arguments));
                    return;
                case Tools.SetPawn:
                    answer(Phase3.SetPawn(arguments));
                    return;
                case Tools.Forbid:
                    answer(Phase3.Forbid(arguments));
                    return;
                case Tools.Saves:
                    answer(Phase3.Saves(arguments));
                    return;
                case Tools.Save:
                {
                    ToolResult? saveResult = Phase3.Save(arguments, DateTime.UtcNow, answer);
                    if (saveResult != null)
                    {
                        answer(saveResult);
                    }
                    return;
                }
                case Tools.Load:
                    answer(Phase3.Load(arguments));
                    return;
                case Tools.AnswerDialog:
                    answer(Phase3.AnswerDialog(arguments));
                    return;
                case Tools.Advance:
                    AdvanceTool(arguments, answer);
                    return;
                case Tools.Pause:
                    answer(PauseTool());
                    return;
                case Tools.Order:
                    answer(OrderTools.Order(arguments));
                    return;
                case Tools.ListBills:
                    answer(BillTools.ListBills(arguments));
                    return;
                case Tools.AddBill:
                    answer(BillTools.AddBill(arguments));
                    return;
                case Tools.TraderStock:
                    answer(TradeTools.TraderStock(arguments));
                    return;
                case Tools.Trade:
                    answer(TradeTools.Trade(arguments));
                    return;
                case Tools.StartResearch:
                    answer(ResearchTools.StartResearch(arguments));
                    return;
                case Tools.MainTabs:
                    answer(MainTabTools.MainTabs(arguments));
                    return;
                case Tools.WorldTile:
                    answer(WorldTileTools.WorldTile(arguments));
                    return;
                case Tools.Caravan:
                    answer(CaravanTools.Caravan(arguments));
                    return;
                case Tools.Designate:
                    answer(WorldUiTools.Designate(arguments));
                    return;
                case Tools.Alerts:
                    answer(WorldUiTools.Alerts(arguments));
                    return;
                case Tools.Letters:
                    answer(WorldUiTools.Letters(arguments));
                    return;
                default:
                    answer(ToolResult.Refused(new Refusal(
                        RefusalCode.NotNow,
                        "The tool " + tool + " is registered but this build has no implementation for it.",
                        "Implemented tools: " + string.Join(", ", Tools.All.Select(spec => spec.Name).ToList()) + ".")));
                    return;
            }
        }

        private ToolResult ServerInfoTool()
        {
            List<string> disabled = selfCheck.DisabledToolsFor();
            ServerInfoSeen seen = Readers.ReadServerInfo(disabled, selfCheck.PassedCount, selfCheck.Failed);
            return ToolResult.Done(ServerInfoReply.ToJson(seen));
        }

        private void AdvanceTool(Json arguments, Action<ToolResult> answer)
        {
            TickWatcher? watcher = TickWatcher.Current;
            if (Current.Game == null || watcher == null)
            {
                answer(ToolResult.Refused(new Refusal(
                    RefusalCode.NoGame,
                    "No game is loaded, so nothing can watch the clock.",
                    "Load a save first.")));
                return;
            }
            AdvanceRequest request = AdvanceRequest.FromArguments(arguments);
            Observation start = Readers.ReadObservation(Find.TickManager.TicksGame, Sections.All);
            List<DialogSeen> dialogs = Readers.ReadDialogs();
            DialogSeen? openDialog = dialogs.Count > 0 ? dialogs[0] : null;
            AdvanceRun? run = AdvanceRun.Start(request, start, openDialog, RealSeconds(), out Refusal? refusal);
            if (run == null)
            {
                answer(ToolResult.Refused(refusal!));
                return;
            }
            if (!SetSpeed(run.Speed))
            {
                answer(ToolResult.Refused(new Refusal(
                    RefusalCode.NotNow,
                    "The game is force-paused by a dialog or loading screen.",
                    "Answer the dialog first, then call advance again.",
                    Json.Object(("dialogs", Json.List(dialogs.Select(Dialogs.ToJson)))))));
                return;
            }
            watcher.Replace(run, answer); // the advance answers later, when a stop rule fires
        }
        private ToolResult PauseTool()
        {
            bool changed = Pausing.PauseTheSpeed(GameClock.Instance);
            TickWatcher.Current?.StopCurrent("pause_called");
            return ToolResult.Done(Json.Object(("changed", changed)));
        }

        private static bool SetSpeed(string speed)
        {
            if (Find.TickManager.ForcePaused)
            {
                return false;
            }
            switch (speed)
            {
                case "normal":
                    Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
                    return true;
                case "fast":
                    Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
                    return true;
                case "superfast":
                    Find.TickManager.CurTimeSpeed = TimeSpeed.Superfast;
                    return true;
                default:
                    Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
                    return true;
            }
        }

        private static double RealSeconds()
        {
            return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        // Self-check: the RimWorld members every tool touches, looked up by
        // reflection. A missing member disables the tools that need it instead
        // of crashing mid-call.
        private sealed class SelfCheck
        {
            private readonly (string Member, string Tool)[] members =
            {
                ("Verse.TickManager.Pause", Tools.Advance),
                ("Verse.TickManager.Paused", Tools.Advance),
                ("Verse.TickManager.CurTimeSpeed", Tools.Advance),
                ("Verse.TickManager.TicksGame", Tools.Advance),
                ("Verse.TickManager.ForcePaused", Tools.Advance),
                ("Verse.HealthUtility.TicksUntilDeathDueToBloodLoss", Tools.Snapshot),
                ("RimWorld.GenHostility.HostileTo", Tools.Snapshot),
                ("RimWorld.StatDefOf.MoveSpeed", Tools.Snapshot),
                ("Verse.WindowStack.WindowsForcePause", Tools.Snapshot),
                ("RimWorld.VersionControl.CurrentVersionStringWithRev", Tools.ServerInfo),
                ("Verse.ModsConfig.ActiveModsInLoadOrder", Tools.ServerInfo),
                ("Verse.AI.Pawn_PathFollower.curPath", Tools.MapGrid),
                ("Verse.AI.Pawn_PathFollower.Destination", Tools.MapGrid),
                ("Verse.AI.Group.Lord.CurLordToil", Tools.MapGrid),
                ("Verse.Map.pathing", Tools.MapGrid),
                ("Verse.Region.Room", Tools.MapGrid),
                ("Verse.PathFinder.FindPathNow", Tools.FindPath),
                ("Verse.AI.PawnPath.NodesReversed", Tools.FindPath),
                ("Verse.AI.Pawn_JobTracker.TryTakeOrderedJob", Tools.Order),
                ("Verse.AI.Job.JobIsSameAs", Tools.Order),
                ("RimWorld.RCellFinder.BestOrderedGotoDestNear", Tools.Order),
                ("RimWorld.FloatMenuUtility.GetAttackAction", Tools.Order),
                ("RimWorld.FloatMenuUtility.UseRangedAttack", Tools.Order),
                ("RimWorld.HealthAIUtility.CanRescueNow", Tools.Order),
                ("RimWorld.HealthAIUtility.FindBestMedicine", Tools.Order),
                ("RimWorld.RestUtility.FindBedFor", Tools.Order),
                ("RimWorld.EquipmentUtility.CanEquip", Tools.Order),
                ("RimWorld.EquipmentUtility.GetPersonaWeaponConfirmationText", Tools.Order),
                ("Verse.AI.HaulAIUtility.HaulToStorageJob", Tools.Order),
                ("RimWorld.BillStack.Bills", Tools.ListBills),
                ("Verse.RecipeDef.AvailableOnNow", Tools.ListBills),
                ("RimWorld.BillStack.AddBill", Tools.AddBill),
                ("RimWorld.BillUtility.MakeNewBill", Tools.AddBill),
                ("RimWorld.Bill_Production.repeatMode", Tools.AddBill),
                ("RimWorld.BillRepeatModeDefOf.TargetCount", Tools.AddBill),
                ("RimWorld.TradeSession.SetupWith", Tools.TraderStock),
                ("RimWorld.TradeSession.Close", Tools.TraderStock),
                ("RimWorld.Tradeable.GetPriceFor", Tools.TraderStock),
                ("RimWorld.Tradeable.CountHeldBy", Tools.TraderStock),
                ("RimWorld.TradeSession.SetupWith", Tools.Trade),
                ("RimWorld.Transferable.AdjustTo", Tools.Trade),
                ("RimWorld.TradeDeal.UpdateCurrencyCount", Tools.Trade),
                ("RimWorld.TradeDeal.DoesTraderHaveEnoughSilver", Tools.Trade),
                ("RimWorld.TradeDeal.TryExecute", Tools.Trade),
                ("RimWorld.ResearchManager.SetCurrentProject", Tools.StartResearch),
                ("RimWorld.ResearchManager.GetProject", Tools.StartResearch),
                ("Verse.ResearchProjectDef.CanStartNow", Tools.StartResearch),
                ("Verse.ResearchProjectDef.TechprintRequirementMet", Tools.StartResearch),
                ("Verse.Find.MainButtonsRoot", Tools.MainTabs),
                ("RimWorld.MainTabsRoot.OpenTab", Tools.MainTabs),
                ("RimWorld.MainButtonWorker.Activate", Tools.MainTabs),
                ("RimWorld.MainButtonWorker.Visible", Tools.MainTabs),
                ("RimWorld.MainButtonWorker.Disabled", Tools.MainTabs),
                ("Verse.Find.World", Tools.WorldTile),
                ("RimWorld.Planet.WorldGrid.TilesCount", Tools.WorldTile),
                ("RimWorld.Planet.WorldGrid.Tiles", Tools.WorldTile),
                ("RimWorld.Planet.WorldGrid.Item", Tools.WorldTile),
                ("RimWorld.Planet.WorldSelector.SelectFirstOrNextAt", Tools.WorldTile),
                ("RimWorld.Planet.WorldSelector.SelectedTile", Tools.WorldTile),
                ("RimWorld.Page_SelectStartingSite.CanDoNext", Tools.WorldTile),
                ("RimWorld.Page_SelectStartingSite.DoNext", Tools.WorldTile),
                ("RimWorld.Planet.CaravanExitMapUtility.ExitMapAndCreateCaravan", Tools.Caravan),
                ("RimWorld.Planet.Caravan_PathFollower.StartPath", Tools.Caravan),
                ("RimWorld.Planet.CaravanArrivalAction_Enter", Tools.Caravan),
                ("Verse.GetOrGenerateMapUtility.GetOrGenerateMap", Tools.Caravan),
                ("RimWorld.Planet.CaravanEnterMapUtility.Enter", Tools.Caravan),
                ("RimWorld.WorldObjectDefOf.Camp", Tools.Caravan),
                ("RimWorld.JobDefOf.Tame", Tools.Order),
                ("Verse.Pawn.RaceProps", Tools.Order),
                ("Verse.Pawn.WorkTypeIsDisabled", Tools.Order),
                ("RimWorld.Planet.Caravan.pather", Tools.Caravan),
                ("Verse.Find.WorldObjects", Tools.Caravan),
                ("Verse.Map.Tile", Tools.Caravan),
                ("Verse.DesignationCategoryDef.resolvedDesignators", Tools.Designate),
                ("Verse.Designator.DesignateMultiCell", Tools.Designate),
                ("Verse.Designator.CanDesignateCell", Tools.Designate),
                ("Verse.DesignationManager.AllDesignationsAt", Tools.Designate),
                ("Verse.DesignationManager.RemoveDesignation", Tools.Designate),
                ("RimWorld.UIRoot_Play.alerts", Tools.Alerts),
                ("RimWorld.AlertsReadout.activeAlerts", Tools.Alerts),
                ("RimWorld.Alert.Active", Tools.Alerts),
                ("RimWorld.Alert.Label", Tools.Alerts),
                ("RimWorld.Alert.Priority", Tools.Alerts),
                ("Verse.Find.LetterStack", Tools.Letters),
                ("RimWorld.LetterStack.LettersListForReading", Tools.Letters),
                ("RimWorld.LetterStack.RemoveLetter", Tools.Letters),
            };

            public int PassedCount { get; private set; }

            public List<string> Failed { get; } = new List<string>();

            public SelfCheck()
            {
                foreach ((string member, string tool) in members)
                {
                    if (Exists(member))
                    {
                        PassedCount++;
                    }
                    else
                    {
                        Failed.Add(member);
                    }
                }
            }

            public List<string> DisabledToolsFor()
            {
                var disabled = new List<string>();
                foreach ((string member, string tool) in members)
                {
                    if (Failed.Contains(member) && !disabled.Contains(tool))
                    {
                        disabled.Add(tool);
                    }
                }
                return disabled;
            }

            private static bool Exists(string path)
            {
                string[] parts = path.Split('.');
                (Type? type, int index) = ResolveType(parts);
                if (type == null)
                {
                    return false;
                }
                const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
                while (index < parts.Length)
                {
                    MemberInfo[] matches = type.GetMember(parts[index], all);
                    if (matches.Length == 0)
                    {
                        return false;
                    }
                    MemberInfo next = matches[0];
                    type = next is PropertyInfo property ? property.PropertyType
                        : next is FieldInfo field ? field.FieldType
                        : next is MethodInfo method ? method.ReturnType
                        : type;
                    index++;
                }
                return true;
            }

            private static (Type? Type, int PartsUsed) ResolveType(string[] parts)
            {
                for (int take = parts.Length; take >= 1; take--)
                {
                    string name = string.Join(".", parts, 0, take);
                    var found = Type.GetType(name + ", Assembly-CSharp", false)
                        ?? typeof(Verse.TickManager).Assembly.GetType(name, false);
                    if (found != null)
                    {
                        return (found, take);
                    }
                }
                return (null, 0);
            }
        }
    }
}
