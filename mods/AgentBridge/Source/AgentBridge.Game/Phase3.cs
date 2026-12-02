using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgentBridge.Core;
using RimWorld;
using Verse;

namespace AgentBridge.Game
{
    // Phase-3 act tools. Every write replies with what changed, read back
    // from the game after the change (rule 2).
    public static class Phase3
    {
        private const int MinimumSaveBytes = 10 * 1024;

        // GenFilePaths.SaveDataFolderPath does not always match the folder the
        // game writes saves into on macOS, so both candidates are checked.
        public static IReadOnlyList<string> SaveFolderCandidates()
        {
            string personal = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            return new[]
            {
                GenFilePaths.SaveDataFolderPath,
                Path.Combine(personal, "Library", "Application Support", "RimWorld", "Saves"),
            };
        }

        public static string? ExistingSavePath(string name)
        {
            foreach (string folder in SaveFolderCandidates())
            {
                string path = Path.Combine(folder, name + ".rws");
                if (File.Exists(path))
                {
                    return path;
                }
            }
            return null;
        }

        public static string SaveFolderForWrite()
        {
            foreach (string folder in SaveFolderCandidates())
            {
                if (Directory.Exists(folder) && Directory.GetFiles(folder, "*.rws").Length > 0)
                {
                    return folder;
                }
            }
            return GenFilePaths.SaveDataFolderPath;
        }

        // ---- draft ----

        public static ToolResult Draft(Json arguments)
        {
            var changes = new List<Json>();
            var unchanged = new List<string>();
            var refused = new List<Json>();
            bool drafted = arguments.Get("drafted")?.AsBool ?? true;
            foreach (Json id in arguments.Get("pawnIds")?.Items ?? new List<Json>())
            {
                Pawn? pawn = FindCurrentPawn(id.AsText);
                if (pawn == null)
                {
                    refused.Add(Json.Object(("id", id.AsText), ("why", "No pawn has this id.")));
                    continue;
                }
                if (pawn.Downed)
                {
                    refused.Add(Json.Object(("id", id.AsText), ("why", pawn.LabelShort + " is downed.")));
                    continue;
                }
                if (pawn.drafter.Drafted == drafted)
                {
                    unchanged.Add(id.AsText);
                    continue;
                }
                pawn.drafter.Drafted = drafted;
                changes.Add(Json.Object(("id", id.AsText), ("drafted", pawn.drafter.Drafted)));
            }
            return ToolResult.Done(Json.Object(
                ("changed", Json.TextList(changes.Select(change => change.Get("id")!.AsText))),
                ("details", Json.List(changes)),
                ("unchanged", Json.TextList(unchanged)),
                ("refused", Json.List(refused))));
        }

        private static Pawn? FindCurrentPawn(string id)
        {
            Map? map = Find.CurrentMap;
            if (map == null)
            {
                return null;
            }
            return map.mapPawns.FreeColonistsSpawned.FirstOrDefault(pawn => Readers.PawnId(pawn) == id);
        }

        // ---- set_pawn ----

        public static ToolResult SetPawn(Json arguments)
        {
            string id = arguments.TextOrNull("id") ?? "";
            Pawn? pawn = FindCurrentPawn(id);
            if (pawn == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NotFound, "No colonist has id " + id + ".", "Call snapshot and read the ids."));
            }
            var before = new Dictionary<string, Json>();
            var after = new Dictionary<string, Json>();
            Json? work = arguments.Get("work");
            if (work != null)
            {
                if (pawn.workSettings == null)
                {
                    return ToolResult.Refused(new Refusal(RefusalCode.NotNow, pawn.LabelShort + " cannot do work.", "The pawn's work settings are missing."));
                }
                foreach (KeyValuePair<string, Json> pair in work.Fields)
                {
                    WorkTypeDef? workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(pair.Key);
                    int priority = (int)pair.Value.AsNumber;
                    if (workType == null)
                    {
                        return ToolResult.Refused(new Refusal(RefusalCode.NotInList, "`work." + pair.Key + "` is not a work type.", "Use a defName such as Cooking or Doctor."));
                    }
                    int before0 = pawn.workSettings.GetPriority(workType);
                    pawn.workSettings.SetPriority(workType, priority);
                    before["work." + pair.Key] = before0;
                    after["work." + pair.Key] = pawn.workSettings.GetPriority(workType);
                }
            }
            if (arguments.Get("selfTend") != null)
            {
                bool selfTend = arguments.Get("selfTend")!.AsBool;
                if (pawn.playerSettings != null)
                {
                    before["selfTend"] = pawn.playerSettings.selfTend;
                    pawn.playerSettings.selfTend = selfTend;
                    after["selfTend"] = pawn.playerSettings.selfTend;
                }
            }
            if (arguments.TextOrNull("hostilityResponse") != null)
            {
                string wanted = arguments.TextOrNull("hostilityResponse")!;
                var modes = new Dictionary<string, HostilityResponseMode>(StringComparer.OrdinalIgnoreCase)
                {
                    ["attack"] = HostilityResponseMode.Attack,
                    ["flee"] = HostilityResponseMode.Flee,
                    ["ignore"] = HostilityResponseMode.Ignore,
                };
                if (!modes.TryGetValue(wanted, out HostilityResponseMode mode))
                {
                    return ToolResult.Refused(new Refusal(RefusalCode.NotInList, "`hostilityResponse` is not a response mode.", "Use attack, flee, or ignore."));
                }
                if (pawn.playerSettings != null)
                {
                    before["hostilityResponse"] = pawn.playerSettings.hostilityResponse.ToString();
                    pawn.playerSettings.hostilityResponse = mode;
                    after["hostilityResponse"] = pawn.playerSettings.hostilityResponse.ToString();
                }
            }
            string? allowedArea = arguments.TextOrNull("allowedArea");
            if (allowedArea != null && pawn.playerSettings != null)
            {
                Map? map = Find.CurrentMap;
                if (map == null)
                {
                    return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No map is loaded.", "Load a save first."));
                }
                if (allowedArea == "unrestricted")
                {
                    before["allowedArea"] = pawn.playerSettings.AreaRestrictionInPawnCurrentMap?.Label ?? "unrestricted";
                    pawn.playerSettings.AreaRestrictionInPawnCurrentMap = null;
                    after["allowedArea"] = "unrestricted";
                }
                else
                {
                    Area? area = map.areaManager.AllAreas.FirstOrDefault(candidate => candidate.Label == allowedArea);
                    if (area == null)
                    {
                        return ToolResult.Refused(new Refusal(RefusalCode.NotFound, "No allowed area is named " + allowedArea + ".", "Create the area first, or check the label in the game."));
                    }
                    before["allowedArea"] = pawn.playerSettings.AreaRestrictionInPawnCurrentMap?.Label ?? "unrestricted";
                    pawn.playerSettings.AreaRestrictionInPawnCurrentMap = area;
                    after["allowedArea"] = pawn.playerSettings.AreaRestrictionInPawnCurrentMap?.Label ?? "unrestricted";
                }
            }
            var beforeFields = before.Select(pair => (pair.Key, (Json)pair.Value)).ToArray();
            var afterFields = after.Select(pair => (pair.Key, (Json)pair.Value)).ToArray();
            return ToolResult.Done(Json.Object(
                ("id", id),
                ("changed", before.Count > 0),
                ("before", Json.Object(beforeFields)),
                ("after", Json.Object(afterFields))));
        }

        // ---- forbid ----

        public static ToolResult Forbid(Json arguments)
        {
            bool forbidden = arguments.Get("forbidden")?.AsBool ?? true;
            var changed = new List<string>();
            var unchanged = new List<string>();
            var refused = new List<Json>();
            Map? map = Find.CurrentMap;
            foreach (Json id in arguments.Get("ids")?.Items ?? new List<Json>())
            {
                string thingId = id.AsText;
                Thing? thing = map?.listerThings.AllThings.FirstOrDefault(candidate => candidate.ThingID == thingId);
                if (thing == null)
                {
                    refused.Add(Json.Object(("id", thingId), ("why", "No thing has this id.")));
                    continue;
                }
                if (thing.IsForbidden(Faction.OfPlayer) == forbidden)
                {
                    unchanged.Add(thingId);
                    continue;
                }
                thing.SetForbidden(forbidden);
                changed.Add(thingId);
            }
            return ToolResult.Done(Json.Object(
                ("changed", Json.TextList(changed)),
                ("unchanged", Json.TextList(unchanged)),
                ("refused", Json.List(refused)),
                ("forbidden", forbidden)));
        }

        // ---- saves ----

        public static ToolResult Saves(Json arguments)
        {
            int limit = (int)(arguments.NumberOrNull("limit") ?? 20);
            string folder = SaveFolderForWrite();
            var directory = new DirectoryInfo(folder);
            if (!directory.Exists)
            {
                return ToolResult.Done(Json.Object(("saves", Json.List()), ("folder", folder)));
            }
            var saves = directory.GetFiles("*.rws")
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Take(limit)
                .Select(file => Json.Object(
                    ("name", Path.GetFileNameWithoutExtension(file.Name)),
                    ("writtenAt", file.LastWriteTimeUtc.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)),
                    ("bytes", file.Length)))
                .ToList();
            return ToolResult.Done(Json.Object(("saves", Json.List(saves)), ("folder", folder)));
        }

        // ---- save ----

        public static ToolResult? Save(Json arguments, DateTime callStart, Action<ToolResult> answer)
        {
            string name = arguments.TextOrNull("name") ?? "";
            bool overwrite = arguments.Get("overwrite")?.AsBool ?? false;
            if (string.IsNullOrWhiteSpace(name))
            {
                return ToolResult.Refused(new Refusal(RefusalCode.MissingArgument, "`name` is required.", "Send a save name such as pre-raid."));
            }
            string? existing = ExistingSavePath(name);
            if (existing != null && !overwrite)
            {
                var oldFile = new FileInfo(existing);
                return ToolResult.Refused(new Refusal(
                    RefusalCode.NotNow,
                    "A save named " + name + " already exists, written " + oldFile.LastWriteTimeUtc.ToString("yyyy-MM-dd HH:mm:ss") + ".",
                    "Send a new name, or send overwrite: true to replace it.",
                    Json.Object(("existingPath", existing), ("existingBytes", oldFile.Length))));
            }
            if (Current.Game == null || Find.CurrentMap == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No game is loaded.", "Load a save first."));
            }
            GameDataSaveLoader.SaveGame(name);
            TickWatcher.Current?.WatchSave(name, callStart, answer);
            // the answer comes from WatchSave once the file checks pass
            return null;
        }

        // Called from the tick watcher each frame until the save checks pass.
        public static ToolResult? SaveChecks(string name, DateTime callStart)
        {
            string? path = ExistingSavePath(name);
            if (path == null)
            {
                path = Path.Combine(SaveFolderForWrite(), name + ".rws");
            }
            var file = new FileInfo(path);
            if (!file.Exists)
            {
                return file.Exists || NowSeconds() - UnixSeconds(callStart) < 30 ? null : SaveNotWritten(name, "the file never appeared");
            }
            file.Refresh();
            if (file.Length < MinimumSaveBytes)
            {
                return NowSeconds() - UnixSeconds(callStart) < 30 ? null : SaveNotWritten(name, "the file is only " + file.Length + " bytes");
            }
            if (file.LastWriteTimeUtc < callStart)
            {
                return NowSeconds() - UnixSeconds(callStart) < 30 ? null : SaveNotWritten(name, "the file is older than the save call");
            }
            return ToolResult.Done(Json.Object(
                ("saved", name),
                ("path", path),
                ("verified", Json.Object(("bytes", file.Length), ("writtenSecondsAgo", Math.Round(NowSeconds() - UnixSeconds(callStart) - (NowSeconds() - UnixSeconds(file.LastWriteTimeUtc)), 0))))));
        }

        private static ToolResult SaveNotWritten(string name, string why)
        {
            return ToolResult.Refused(new Refusal(
                RefusalCode.SaveNotWritten,
                "The save " + name + " failed: " + why + ".",
                "Check the game log and try a different name."));
        }

        private static double NowSeconds()
        {
            return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        private static double UnixSeconds(DateTime time)
        {
            return (time - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        // ---- load ----

        public static ToolResult Load(Json arguments)
        {
            string name = arguments.TextOrNull("name") ?? "";
            string? path = ExistingSavePath(name);
            if (path == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NotFound, "No save is named " + name + ".", "Call saves to list the saves on disk."));
            }
            TickWatcher.Current?.NoteGameUnloadIncoming();
            GameDataSaveLoader.LoadGame(name);
            return ToolResult.Done(Json.Object(("loaded", name)));
        }

        // ---- answer_dialog ----

        public static ToolResult AnswerDialog(Json arguments)
        {
            int windowId = (int)(arguments.Get("windowId")?.AsNumber ?? 0);
            Window? target = Find.WindowStack.Windows.FirstOrDefault(window => window.ID == windowId);
            if (target == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NotFound, "No window has id " + windowId + ".", "Call snapshot and read the dialog's windowId."));
            }
            target.Close();
            var stillOpen = Readers.ReadDialogs().Select(dialog => dialog.Kind).ToList();
            return ToolResult.Done(Json.Object(
                ("closed", true),
                ("stillOpen", Json.TextList(stillOpen))));
        }
    }
}
