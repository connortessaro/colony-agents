using System;
using System.IO;
using UnityEngine;
using Verse;

namespace ColonyAgents.Game
{
    public class ColonyAgentsMod : Mod
    {
        public static ColonyAgentsSettings Settings = null!;

        private string? mostCallsPerDayText;

        public ColonyAgentsMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<ColonyAgentsSettings>();
        }

        public static string ConfFilePath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".colony-agents.conf");
        }

        public override string SettingsCategory()
        {
            return "Colony Agents";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var list = new Listing_Standard();
            list.Begin(inRect);
            list.CheckboxLabeled("Let AI minds play the colonists", ref Settings.AgentsPlay);
            list.Gap();
            list.Label("Each colonist asks the model what to do every 10 seconds of game time. This uses your API quota.");
            list.Gap();
            list.TextFieldNumericLabeled("Most model calls per in-game day", ref Settings.MostCallsPerDay, ref mostCallsPerDayText, 1);
            list.Label("When the colony makes this many calls in one in-game day, the AI minds turn off.");
            list.Gap();
            list.Label(File.Exists(ConfFilePath()) ? "Model file: found" : "Model file missing: create ~/.colony-agents.conf");
            list.End();
        }
    }
}
