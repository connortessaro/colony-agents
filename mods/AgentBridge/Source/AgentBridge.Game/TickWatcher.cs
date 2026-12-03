using System;
using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using RimWorld;
using Verse;

namespace AgentBridge.Game
{
    // Runs once per game tick while an advance is active. Compares this tick
    // with the last one, feeds the stop rules, pauses the game when a rule
    // fires, and answers the waiting advance call. Also records the event
    // log on every frame, paused or not. Everything here is on the main
    // thread; a crash in the recording path must never stop the clock, so
    // both overrides are guarded.
    public class TickWatcher : GameComponent
    {
        private AdvanceRun? run;
        private Action<ToolResult>? answer;
        private long lastTick = -1;
        private bool pausedByAgent;
        private Verse.Game? lastGame;

        // static: the sequence counter survives save loads, per design §6
        private static readonly EventStore events = new EventStore();

        private readonly Dictionary<string, DiffInput> colonistState = new Dictionary<string, DiffInput>();
        private readonly HashSet<string> hostileIds = new HashSet<string>();
        private int fireCells;
        private bool lastForcePause;
        private readonly HashSet<string> archiveSeen = new HashSet<string>();
        private int ticksSinceLetterScan;
        private int ticksSinceFireScan;
        private long lastRecordTick = -1;

        public static TickWatcher? Current { get; private set; }

        public TickWatcher(Verse.Game game)
        {
            Current = this;
        }

        public static bool PausedByAgent => Current != null && Current.pausedByAgent;

        public static void NoteAgentPause()
        {
            SetPausedByAgent(true);
        }

        private static void SetPausedByAgent(bool value)
        {
            if (Current != null)
            {
                Current.pausedByAgent = value;
            }
        }

        public void StartAdvance(AdvanceRun newRun, Action<ToolResult> whenStopped)
        {
            if (run != null && answer != null)
            {
                AdvanceStop replaced = run.Stop(StopReason.Replaced, Find.TickManager.TicksGame, Now(), Json.Object());
                answer(ToolResult.Done(replaced.ToJson()));
            }
            run = newRun;
            answer = whenStopped;
            lastTick = -1;
            events.Add(Find.TickManager.TicksGame, "advance_started", "advance started at speed " + newRun.Speed);
            AgentBridgeMod.Log("advance started at speed " + newRun.Speed);
        }

        public void Replace(AdvanceRun newRun, Action<ToolResult> whenStopped)
        {
            StartAdvance(newRun, whenStopped);
        }

        public void StopCurrentForUnload()
        {
            if (run != null && answer != null)
            {
                AdvanceStop stopped = run.Stop(StopReason.GameUnloaded, Find.TickManager.TicksGame, Now(), Json.Object());
                Action<ToolResult> answerNow = answer;
                run = null;
                answer = null;
                events.Add(stopped.AtTick, "advance_stopped", "advance stopped: " + StopReason.GameUnloaded);
                answerNow(ToolResult.Done(stopped.ToJson()));
            }
        }

        public void StopCurrent(string because)
        {
            if (run == null || answer == null)
            {
                return;
            }
            AdvanceStop stopped = run.Stop(because, Find.TickManager.TicksGame, Now(), Json.Object());
            Action<ToolResult> answerNow = answer;
            run = null;
            answer = null;
            events.Add(stopped.AtTick, "advance_stopped", "advance stopped: " + because);
            answerNow(ToolResult.Done(stopped.ToJson()));
        }

        private string? pendingSaveName;
        private DateTime pendingSaveStart;

        // Defers the save answer until the file checks pass (RimWorld writes
        // the save over several frames).
        public void NoteGameUnloadIncoming()
        {
            // nothing extra: FinalizeInit answers a running advance; the save
            // watcher answers below with save_not_written if it never appeared
        }

        public Json EventsReply(Json arguments)
        {
            long since = (long)(arguments.Get("since")?.AsNumber ?? 0);
            string[]? kinds = arguments.Get("kinds")?.Items?.Select(item => item.AsText).ToArray();
            string? pawnId = arguments.TextOrNull("pawnId");
            double limitValue = arguments.NumberOrNull("limit") ?? 100;
            var (matched, missed) = events.Since((long)since, kinds, pawnId, (int)limitValue);
            return Json.Object(
                ("events", Json.List(matched.Select(entry => entry.ToJson()))),
                ("lastSeq", events.LastSeq),
                ("missed", missed));
        }

        public override void GameComponentUpdate()
        {
            try
            {
                StopRunPastRealTimeLimit();
                RecordFrame();
                AnswerSaveIfReady();
            }
            catch (Exception crash)
            {
                FailSafely("event recording crashed: " + crash.Message);
            }
        }

        // The real-time limit lives in OnFrame, which the tick path only
        // reaches while ticks advance. If the game pauses mid-advance (a
        // threat letter, a dialog), ticks stop and the run would hang forever
        // with the game paused, so the deadline is checked every frame.
        private void StopRunPastRealTimeLimit()
        {
            if (run == null || answer == null)
            {
                return;
            }
            AdvanceStop? stop = run.OnFrame(new FrameSeen(), Find.TickManager.TicksGame, Now(),
                () => Readers.ReadObservation(Find.TickManager.TicksGame, Sections.All));
            if (stop != null)
            {
                Finish(stop);
            }
        }

        private Action<ToolResult>? pendingSaveAnswer;

        public bool WatchSave(string name, DateTime callStart, Action<ToolResult> answer)
        {
            if (pendingSaveName != null)
            {
                return false;
            }
            pendingSaveName = name;
            pendingSaveStart = callStart;
            pendingSaveAnswer = answer;
            return true;
        }

        private void AnswerSaveIfReady()
        {
            if (pendingSaveName == null || pendingSaveAnswer == null)
            {
                return;
            }
            ToolResult? result = Phase3.SaveChecks(pendingSaveName, pendingSaveStart);
            if (result != null)
            {
                Action<ToolResult> answerNow = pendingSaveAnswer;
                string saved = pendingSaveName;
                pendingSaveName = null;
                pendingSaveAnswer = null;
                if (result.Refusal == null)
                {
                    events.Add(Find.TickManager.TicksGame, "save_written", "save " + saved + " written and verified");
                }
                answerNow(result);
            }
        }

        private void RecordFrame()
        {
            if (Current != this)
            {
                Current = this;
            }
            if (Find.CurrentMap == null)
            {
                return;
            }
            bool forcePause = Find.WindowStack.WindowsForcePause;
            if (forcePause && !lastForcePause)
            {
                DialogSeen? dialog = Readers.ReadDialogs().FirstOrDefault();
                events.Add(Find.TickManager.TicksGame, "force_pause_window",
                    dialog == null ? "a window force-paused the game"
                    : (dialog.Title ?? dialog.Kind) + " force-paused the game");
            }
            lastForcePause = forcePause;

            if (Find.TickManager.TicksGame != lastRecordTick)
            {
                lastRecordTick = Find.TickManager.TicksGame;
                RecordDiffs(Readers.ReadObservation(Find.TickManager.TicksGame, Sections.EveryTick));
            }
            ticksSinceLetterScan++;
            if (ticksSinceLetterScan >= 60)
            {
                ticksSinceLetterScan = 0;
                RecordLetters();
            }
            ticksSinceFireScan++;
            if (ticksSinceFireScan >= 60)
            {
                ticksSinceFireScan = 0;
                RecordFires();
            }
        }

        public override void GameComponentTick()
        {
            try
            {
                Tick();
            }
            catch (Exception crash)
            {
                FailSafely("tick processing crashed: " + crash.Message);
            }
        }

        private void Tick()
        {
            if (run == null || answer == null)
            {
                return;
            }
            long tick = Find.TickManager.TicksGame;
            if (lastTick >= 0 && tick == lastTick)
            {
                return;
            }
            lastTick = tick;
            lastGame = Verse.Current.Game ?? lastGame;

            AdvanceRun active = run;
            Action<ToolResult> answerNow = answer;

            Sections due = active.Due(tick);
            Observation now = Readers.ReadObservation(tick, due);

            AdvanceStop? stop = active.OnTick(now, Now());
            if (stop == null)
            {
                FrameSeen frame = new FrameSeen
                {
                    GameChanged = Verse.Current.Game != lastGame,
                    Dialog = Readers.ReadDialogs().FirstOrDefault(),
                    PausedBySomeoneElse = Find.TickManager.Paused && !pausedByAgent,
                };
                stop = active.OnFrame(frame, tick, Now(), () => Readers.ReadObservation(Find.TickManager.TicksGame, Sections.All));
            }
            if (stop != null)
            {
                Finish(stop);
            }
        }

        private void Finish(AdvanceStop stop)
        {
            Action<ToolResult>? answerNow = answer;
            run = null;
            answer = null;
            Pausing.PauseTheSpeed(GameClock.Instance);
            events.Add(stop.AtTick, "advance_stopped", "advance stopped: " + stop.Because);
            answerNow?.Invoke(ToolResult.Done(stop.ToJson()));
            AgentBridgeMod.Log("advance stopped: " + stop.Because + " at tick " + stop.AtTick);
        }

        public override void FinalizeInit()
        {
            // a save load or a new game while an advance runs ends it
            if (run != null && answer != null)
            {
                AdvanceStop stopped = run.Stop(StopReason.GameUnloaded, Find.TickManager.TicksGame, Now(), Json.Object());
                Action<ToolResult> answerNow = answer;
                run = null;
                answer = null;
                events.Add(stopped.AtTick, "advance_stopped", "advance stopped: " + StopReason.GameUnloaded);
                answerNow(ToolResult.Done(stopped.ToJson()));
            }
            Current = this;
            lastGame = Verse.Current.Game;
            events.Add(Find.TickManager.TicksGame, "game_loaded", "a game was loaded");
        }

        // Records the colonist and hostile diffs. Returns quietly on failure —
        // the next tick retries.
        private void RecordDiffs(Observation now)
        {
            long tick = now.Tick;
            foreach ((long eventTick, string kind, string text, string pawnId) in EventDiffs.ColonistEvents(tick, colonistState, now.Colonists.Select(colonist => new DiffInput
            {
                Id = colonist.Id,
                Name = colonist.Name,
                Downed = colonist.Downed,
                MentalState = colonist.MentalState,
                InjuryCount = colonist.Injuries.Count,
            })))
            {
                events.Add(eventTick, kind, text, pawnId);
            }
            Dictionary<string, DiffInput> fresh = EventDiffs.ToStateMap(now.Colonists);
            colonistState.Clear();
            foreach (KeyValuePair<string, DiffInput> pair in fresh)
            {
                colonistState[pair.Key] = pair.Value;
            }

            foreach ((long eventTick, string kind, string text, string pawnId) in EventDiffs.HostileEvents(
                tick, hostileIds, now.Hostiles.Select(hostile => (hostile.Id, hostile.Label, hostile.Why))))
            {
                events.Add(eventTick, kind, text, pawnId);
            }
            foreach (HostileSeen hostile in now.Hostiles)
            {
                hostileIds.Add(hostile.Id);
                if (hostile.Why == "manhunter")
                {
                    manhunterSeen.Add(hostile.Id);
                }
            }
        }

        private readonly HashSet<string> manhunterSeen = new HashSet<string>();

        private void RecordLetters()
        {
            try
            {
                foreach (IArchivable archivable in Find.Archive.ArchivablesListForReading)
                {
                    string key = archivable.CreatedTicksGame + "|" + archivable.ArchivedLabel;
                    if (archiveSeen.Add(key))
                    {
                        events.Add(archivable.CreatedTicksGame, "letter", archivable.ArchivedLabel);
                    }
                }
            }
            catch (Exception failed)
            {
                AgentBridgeMod.Log("letter scan failed: " + failed.Message);
            }
        }

        private void RecordFires()
        {
            Map? map = Find.CurrentMap;
            if (map == null)
            {
                return;
            }
            int fires = map.listerThings.ThingsOfDef(ThingDefOf.Fire).Count;
            if (EventDiffs.FireEvent(Find.TickManager.TicksGame, fireCells, fires) is (long tick, string kind, string text))
            {
                events.Add(tick, kind, text);
            }
            fireCells = fires;
        }

        private void FailSafely(string message)
        {
            AgentBridgeMod.Log(message);
            if (run != null && answer != null)
            {
                AdvanceStop stopped = run.Stop(RefusalCode.InternalError, Find.TickManager.TicksGame, Now(), Json.Object(("crash", message)));
                Action<ToolResult> answerNow = answer;
                run = null;
                answer = null;
                Pausing.PauseTheSpeed(GameClock.Instance);
                answerNow(ToolResult.Refused(new Refusal(
                    RefusalCode.InternalError,
                    "The advance stopped because the tick watcher crashed: " + message,
                    "The game is paused. Check the game log, then call advance again.")));
            }
        }

        private static double Now()
        {
            return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }
    }
}
