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
            if (Find.CurrentMap == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No map is loaded.", "Load a save first."));
            }

            // validate everything before the first mutation, so a refusal
            // never leaves half-applied settings (rule 2)
            Json? work = arguments.Get("work");
            var workPairs = new List<(WorkTypeDef Type, int Priority)>();
            if (work != null)
            {
                if (pawn.workSettings == null)
                {
                    return ToolResult.Refused(new Refusal(RefusalCode.NotNow, pawn.LabelShort + " cannot do work.", "The pawn's work settings are missing."));
                }
                foreach (KeyValuePair<string, Json> pair in work.Fields)
                {
                    if (pair.Value.Kind != JsonKind.Number || pair.Value.AsNumber is < 0 or > 4)
                    {
                        return ToolResult.Refused(new Refusal(RefusalCode.WrongType, "`work." + pair.Key + "` must be a priority from 0 to 4.", "0 is off, 4 is lowest, 1 is highest."));
                    }
                    WorkTypeDef? workType = DefDatabase<WorkTypeDef>.GetNamedSilentFail(pair.Key);
                    if (workType == null)
                    {
                        return ToolResult.Refused(new Refusal(RefusalCode.NotInList, "`work." + pair.Key + "` is not a work type.", "Use a defName such as Cooking or Doctor."));
                    }
                    workPairs.Add((workType, (int)pair.Value.AsNumber));
                }
            }
            string? allowedArea = arguments.TextOrNull("allowedArea");
            Area? resolvedArea = null;
            if (allowedArea != null && allowedArea != "unrestricted")
            {
                resolvedArea = Find.CurrentMap.areaManager.AllAreas.FirstOrDefault(candidate => candidate.Label == allowedArea);
                if (resolvedArea == null)
                {
                    return ToolResult.Refused(new Refusal(RefusalCode.NotFound, "No allowed area is named " + allowedArea + ".", "Create the area first, or check the label in the game."));
                }
            }
            string? wantedResponse = arguments.TextOrNull("hostilityResponse");
            HostilityResponseMode responseMode = HostilityResponseMode.Attack;
            if (wantedResponse != null)
            {
                var modes = new Dictionary<string, HostilityResponseMode>(StringComparer.OrdinalIgnoreCase)
                {
                    ["attack"] = HostilityResponseMode.Attack,
                    ["flee"] = HostilityResponseMode.Flee,
                    ["ignore"] = HostilityResponseMode.Ignore,
                };
                if (!modes.TryGetValue(wantedResponse, out responseMode))
                {
                    return ToolResult.Refused(new Refusal(RefusalCode.NotInList, "`hostilityResponse` is not a response mode.", "Use attack, flee, or ignore."));
                }
            }

            // apply and read back
            var before = new Dictionary<string, Json>();
            var after = new Dictionary<string, Json>();
            if (pawn.workSettings != null)
            {
                foreach ((WorkTypeDef Type, int Priority) pair in workPairs)
                {
                    int before0 = pawn.workSettings.GetPriority(pair.Type);
                    pawn.workSettings.SetPriority(pair.Type, pair.Priority);
                    int readBack = pawn.workSettings.GetPriority(pair.Type);
                    before["work." + pair.Type.defName] = before0;
                    after["work." + pair.Type.defName] = readBack;
                }
            }
            if (arguments.Get("selfTend") != null && pawn.playerSettings != null)
            {
                bool selfTend = arguments.Get("selfTend")!.AsBool;
                before["selfTend"] = pawn.playerSettings.selfTend;
                pawn.playerSettings.selfTend = selfTend;
                after["selfTend"] = pawn.playerSettings.selfTend;
            }
            if (wantedResponse != null && pawn.playerSettings != null)
            {
                before["hostilityResponse"] = pawn.playerSettings.hostilityResponse.ToString();
                pawn.playerSettings.hostilityResponse = responseMode;
                after["hostilityResponse"] = pawn.playerSettings.hostilityResponse.ToString();
            }
            if (allowedArea != null && pawn.playerSettings != null)
            {
                before["allowedArea"] = pawn.playerSettings.AreaRestrictionInPawnCurrentMap?.Label ?? "unrestricted";
                pawn.playerSettings.AreaRestrictionInPawnCurrentMap = allowedArea == "unrestricted" ? null : resolvedArea;
                after["allowedArea"] = pawn.playerSettings.AreaRestrictionInPawnCurrentMap?.Label ?? "unrestricted";
            }
            bool changed = before.Count > 0 && before.Any(pair => !JsonEquals(pair.Value, after.TryGetValue(pair.Key, out Json? value) ? value ?? Json.Null : Json.Null));
            var beforeFields = before.Select(pair => (pair.Key, (Json)pair.Value)).ToArray();
            var afterFields = after.Select(pair => (pair.Key, (Json)pair.Value)).ToArray();
            return ToolResult.Done(Json.Object(
                ("id", id),
                ("changed", changed),
                ("before", Json.Object(beforeFields)),
                ("after", Json.Object(afterFields))));
        }

        private static bool JsonEquals(Json a, Json b) => a.ToString() == b.ToString();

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
            ToolResult? booting = RefuseWhileBooting("save");
            if (booting != null)
            {
                return booting;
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
            if (TickWatcher.Current == null || !TickWatcher.Current.WatchSave(name, callStart, answer))
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.NotNow,
                    "A save is already being written and verified.",
                    "Wait a few seconds, then call save again."));
            }
            GameDataSaveLoader.SaveGame(name);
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
                ("verified", Json.Object(("bytes", file.Length), ("writtenSecondsAgo", Math.Round(NowSeconds() - UnixSeconds(file.LastWriteTimeUtc), 0))))));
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

        private static ToolResult? RefuseWhileBooting(string tool)
        {
            if (LongEventHandler.AnyEventNowOrWaiting)
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.NotNow,
                    "The game is starting up or running a long event, so " + tool + " would deadlock inside it.",
                    "Wait until the main menu or the colony view is up, then call again."));
            }
            return null;
        }

        public static ToolResult Load(Json arguments)
        {
            ToolResult? booting = RefuseWhileBooting("load");
            if (booting != null)
            {
                return booting;
            }
            string name = arguments.TextOrNull("name") ?? "";
            string? path = ExistingSavePath(name);
            if (path == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NotFound, "No save is named " + name + ".", "Call saves to list the saves on disk."));
            }
            TickWatcher.Current?.StopCurrentForUnload();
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
            bool pausedAgain = Pausing.CloseWindowAndStayPaused(GameClock.Instance, () => target.Close());
            var stillOpen = Readers.ReadDialogs().Select(dialog => dialog.Kind).ToList();
            return ToolResult.Done(Json.Object(
                ("closed", true),
                ("pausedAgain", pausedAgain),
                ("stillOpen", Json.TextList(stillOpen))));
        }
    }
}
