using System;
using System.IO;
using ColonyAgents.Core;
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

        public static ModelSettings? ReadModelFile(out string problem)
        {
            string path = ConfFilePath();
            if (!File.Exists(path))
            {
                problem = "no model file at " + path;
                return null;
            }
            ModelSettings loaded = ModelSettings.Parse(File.ReadAllLines(path));
            if (loaded.Problem != null)
            {
                problem = "the model file is not usable: " + loaded.Problem;
                return null;
            }
            problem = "";
            return loaded;
        }

        public override string SettingsCategory()
        {
            return "Colony Agents";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var list = new Listing_Standard();
            list.Begin(inRect);
            list.Label("Each colony has its own overseer switch: the Play and Take control button at the top of the screen.");
            list.Gap();
            list.CheckboxLabeled("Let AI minds play the colonists", ref Settings.PawnMindsPlay);
            list.Gap();
            list.Label("After each answer, a colonist waits 10 to 30 seconds of game time and real time before it asks the model again. Something that happens to the colonist can wake it sooner. This uses your API quota.");
            list.Gap();
            list.TextFieldNumericLabeled("Most model calls per colonist per in-game day", ref Settings.MostCallsPerDay, ref mostCallsPerDayText, 1);
            list.Label("The colony turns the AI minds off when it makes this many calls times the number of colonists in one in-game day.");
            list.Gap();
            list.Label(File.Exists(ConfFilePath()) ? "Model file: found" : "Model file missing: create ~/.colony-agents.conf");
            list.End();
        }
    }
}
