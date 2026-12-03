using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public static class Dialogs
    {
        public static Json ToJson(DialogSeen dialog)
        {
            return Json.Object(
                ("windowId", dialog.WindowId),
                ("kind", dialog.Kind),
                ("title", dialog.Title),
                ("text", dialog.Text),
                ("choices", Json.List(dialog.Choices.Select((label, index) => Json.Object(("index", index), ("label", label))))));
        }
    }

    public static class SnapshotReply
    {
        public static readonly IReadOnlyList<string> SectionNames = new[] { "colonists", "hostiles", "dialogs" };

        public static Json ToJson(SnapshotSeen seen, IReadOnlyCollection<string> sections)
        {
            Json reply = Json.Object();
            if (sections.Contains("dialogs"))
            {
                reply.Set("dialogs", Json.List(seen.Dialogs.Select(Dialogs.ToJson)));
            }
            if (sections.Contains("colonists"))
            {
                reply.Set("colonists", Json.List(seen.Colonists.Select(Colonist)));
            }
            if (sections.Contains("hostiles"))
            {
                List<ColonistSeen> positions = seen.Colonists
                    .Select(colonist => new ColonistSeen { Id = colonist.Id, Name = colonist.Name, X = colonist.X, Z = colonist.Z })
                    .ToList();
                reply.Set("hostiles", Json.List(seen.Hostiles.Select(hostile => StopKinds.Hostile(hostile, positions))));
            }
            return reply;
        }

        public static Json Colonist(ColonistRecord colonist)
        {
            string? whyNot = Facts.WhyNotSelfTend(colonist.Name, colonist.Downed, colonist.SelfTend, colonist.DoctorWorkDisabled);
            return Json.Object(
                ("id", colonist.Id),
                ("name", colonist.Name),
                ("x", colonist.X),
                ("z", colonist.Z),
                ("drafted", colonist.Drafted),
                ("downed", colonist.Downed),
                ("mentalState", colonist.MentalState),
                ("job", colonist.JobKind == null ? Json.Null : Json.Object(
                    ("kind", colonist.JobKind),
                    ("text", colonist.JobText),
                    ("targetId", colonist.JobTargetId))),
                ("healthPercent", Facts.Percent(colonist.HealthFraction)),
                ("painPercent", Facts.Percent(colonist.PainFraction)),
                ("moveSpeedCellsPerSecond", Facts.Round(colonist.MoveSpeedCellsPerSecond, 2)),
                ("bleedRatePerDay", Facts.Round(colonist.BleedRatePerDay, 2)),
                ("hoursToBleedOut", Facts.Round(Facts.HoursToBleedOut(colonist.TicksUntilBleedOut), 1)),
                ("selfTend", colonist.SelfTend),
                ("canTendSelf", whyNot == null),
                ("whyNotSelfTend", whyNot),
                ("medicineSkill", colonist.MedicineSkill),
                ("foodPercent", Facts.Percent(colonist.FoodFraction)),
                ("restPercent", Facts.Percent(colonist.RestFraction)),
                ("mood", Facts.Percent(colonist.MoodFraction)),
                ("breakAt", Facts.Percent(colonist.BreakThresholdFraction)),
                ("worstThoughts", Json.List(colonist.Thoughts
                    .OrderBy(thought => thought.Mood)
                    .Take(3)
                    .Select(thought => Json.Object(("label", thought.Label), ("mood", Facts.Round(thought.Mood, 1)))))),
                ("traits", Json.TextList(colonist.Traits)),
                ("inventory", Json.List(colonist.Held.Select(item => Json.Object(
                    ("label", item.Label),
                    ("where", item.Where),
                    ("count", item.Count),
                    ("def", item.Def),
                    ("loadedAmmo", item.LoadedAmmo == null ? Json.Null : Json.Text(item.LoadedAmmo)),
                    ("ammoCount", item.AmmoCount == null ? Json.Null : (Json)Facts.Round(item.AmmoCount.Value, 0)))))),
                ("weapon", colonist.WeaponLabel == null ? Json.Null : Json.Object(
                    ("label", colonist.WeaponLabel),
                    ("rangeCells", colonist.WeaponRangeCells.HasValue ? Facts.Round(colonist.WeaponRangeCells.Value, 1) : (double?)null))));
        }
    }

    public static class ServerInfoReply
    {
        public const string ModVersion = "0.1.0";
        public const string SupportedGameVersion = "1.6";

        public static Json ToJson(ServerInfoSeen seen)
        {
            return Json.Object(
                ("server", Json.Object(
                    ("name", McpServer.ServerName),
                    ("modVersion", ModVersion),
                    ("protocolVersions", Json.TextList(ProtocolVersions.Supported)))),
                ("game", Json.Object(
                    ("version", seen.GameVersion),
                    ("supported", seen.GameVersion.StartsWith(SupportedGameVersion + ".")),
                    ("loaded", seen.GameLoaded),
                    ("colony", seen.Colony))),
                ("mods", Json.TextList(seen.Mods)),
                ("selfCheck", Json.Object(
                    ("passed", seen.SelfCheckPassed),
                    ("failed", Json.TextList(seen.SelfCheckFailed)))),
                ("disabledTools", Json.TextList(seen.DisabledTools)));
        }
    }
}
