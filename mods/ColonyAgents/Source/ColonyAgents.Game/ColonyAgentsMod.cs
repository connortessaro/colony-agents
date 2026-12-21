using System;
using System.IO;
using ColonyAgents.Core;
using HarmonyLib;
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
            new Harmony(content.PackageId).PatchAll(typeof(ColonyAgentsMod).Assembly);
        }

        public static string ConfFilePath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".colony-agents.conf");
        }

        public static string ModelOverrideFilePath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "colony-agents", "data", "model-override.conf");
        }

        private static string ModelFilePathInUse()
        {
            return File.Exists(ModelOverrideFilePath()) ? ModelOverrideFilePath() : ConfFilePath();
        }

        public static ModelSettings? ReadModelFile(out string problem)
        {
            string path = ModelFilePathInUse();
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
            list.CheckboxLabeled("Let AI minds play the colonists", ref Settings.PawnMindsPlay);
            MindsComponent? minds = Current.Game?.GetComponent<MindsComponent>();
            if (minds != null && minds.StoppedBecause.Length > 0)
            {
                list.Label("The AI minds stopped in this game: " + minds.StoppedBecause);
                if (list.ButtonText("Resume the AI minds in this game"))
                    minds.ResumeInThisGame();
            }
            list.Gap();
            list.Label("After each answer, a colonist waits " + PawnWakePacing.BaseWaitSeconds + " seconds before asking the model again, up to " + PawnWakePacing.BaseWaitSeconds * PawnWakePacing.MostBackoffMultiplier + " seconds while nothing changes. The wait counts both game time and real time. A colonist wakes sooner when something happens, such as a new hostile in sight, an injury, someone speaking to them, or another colonist going down. This uses your API quota.");
            list.Gap();
            list.TextFieldNumericLabeled("Most model calls per colonist per in-game day", ref Settings.MostCallsPerDay, ref mostCallsPerDayText, 1);
            list.Label("When a game makes this many calls times the number of colonists in one in-game day, the AI minds stop in that game. A refused API key or a missing model file also stops them in the game that hit it. Other games are not affected.");
            list.Gap();
            if (File.Exists(ModelOverrideFilePath()))
                list.Label("Model file: a verification check's override is in use, " + ModelOverrideFilePath());
            else
                list.Label(File.Exists(ConfFilePath()) ? "Model file: found" : "Model file missing: create ~/.colony-agents.conf");
            list.End();
        }
    }
}
