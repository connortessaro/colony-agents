using System;
using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using RimWorld;
using Verse;

namespace AgentBridge.Game
{
    public static class MainTabTools
    {
        public static ToolResult MainTabs(Json arguments)
        {
            if (Current.Game == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No game is loaded.", "Load a save first."));
            }
            MainTabsRoot tabs = Find.MainTabsRoot;
            string? wanted = arguments.TextOrNull("click");
            string? openId = tabs.OpenTab?.defName;
            List<MainButtonDef> defs = DefDatabase<MainButtonDef>.AllDefsListForReading
                .OrderBy(def => def.order).ToList();
            if (wanted == null)
            {
                return ToolResult.Done(MainTabsRules.ListReply(openId, defs.Select(def => ReadTab(def.Worker, openId))));
            }
            MainButtonDef? chosen = defs.FirstOrDefault(def =>
                MainTabsRules.Matches(wanted, def.defName, def.label));
            if (chosen == null)
            {
                return ToolResult.Refused(MainTabsRules.UnknownTab(wanted, defs.Select(def => def.defName)));
            }
            if (chosen.Worker.Disabled)
            {
                return ToolResult.Refused(MainTabsRules.DisabledButton(chosen.LabelCap));
            }
            MainTabSeen seen = ReadTab(chosen.Worker, openId);
            chosen.Worker.Activate();
            string? openAfter = tabs.OpenTab?.defName;
            return ToolResult.Done(MainTabsRules.ClickReply(seen, openId, openAfter));
        }

        private static MainTabSeen ReadTab(MainButtonWorker worker, string? openId)
        {
            MainButtonDef def = worker.def;
            return new MainTabSeen
            {
                Id = def.defName,
                Label = def.LabelCap,
                Order = def.order,
                Open = def.defName == openId,
                Minimized = def.minimized,
                Visible = worker.Visible,
                Disabled = worker.Disabled,
                HotKey = def.hotKey?.defName ?? "",
            };
        }
    }
}
