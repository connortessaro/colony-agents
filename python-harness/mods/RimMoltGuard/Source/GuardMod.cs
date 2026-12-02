using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace RimMoltGuard
{
    public class GuardSettings : ModSettings
    {
        public List<string> TurnedOff = new List<string>();

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref TurnedOff, "turnedOff", LookMode.Value);
            if (TurnedOff == null)
            {
                TurnedOff = new List<string>();
            }
        }
    }

    public class GuardMod : Mod
    {
        public static GuardSettings Settings = new GuardSettings();

        public GuardMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<GuardSettings>();
            if (WaitGuard.RimMoltPartsFound())
            {
                new Harmony("local.rimmoltguard").PatchAll();
            }
            else
            {
                Log.Error("[RimMoltGuard] This RimMolt version has no WaitController.Gate or WaitController.Complete. RimMoltGuard does nothing.");
            }
        }

        public override string SettingsCategory()
        {
            return "RimMolt Guard";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard list = new Listing_Standard();
            list.Begin(inRect);
            list.Label("Stop a RimMolt wait_for_event for these causes:");
            foreach (string cause in StopCauses.All)
            {
                bool on = !Settings.TurnedOff.Contains(cause);
                list.CheckboxLabeled(cause, ref on);
                Settings.TurnedOff.Remove(cause);
                if (!on)
                {
                    Settings.TurnedOff.Add(cause);
                }
            }
            list.Label("fireNearColonists means a fire within " + WaitStopRules.FireDistanceCells + " cells of a colonist.");
            list.End();
        }
    }
}
