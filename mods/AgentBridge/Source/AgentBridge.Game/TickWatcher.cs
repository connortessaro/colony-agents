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
    // log on every frame, paused or not.
    public class TickWatcher : GameComponent
    {
        private AdvanceRun? run;
        private Action<ToolResult>? answer;
        private long lastTick = -1;
        private bool pausedByAgent;
        private Verse.Game? lastGame;

        private readonly EventStore events = new EventStore();

        // the last cheap diff state, for event recording
        private readonly Dictionary<string, string> colonistState = new Dictionary<string, string>();
        private readonly HashSet<string> hostileIds = new HashSet<string>();
        private readonly HashSet<int> injuryIds = new HashSet<int>();
        private readonly HashSet<string> manhunterIds = new HashSet<string>();
        private int fireCells;
        private bool lastForcePause;
        private readonly HashSet<string> archiveSeen = new HashSet<string>();
        private int lettersSinceScan;
        private int ticksSinceLetterScan;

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
            // runs every frame, paused or not: the event log must not forget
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
        }

        private long lastRecordTick = -1;

        public override void GameComponentTick()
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
                run = null;
                answer = null;
                if (!Find.TickManager.Paused)
                {
                    SetPausedByAgent(true);
                    Find.TickManager.Pause();
                }
                events.Add(stop.AtTick, "advance_stopped", "advance stopped: " + stop.Because);
                answerNow(ToolResult.Done(stop.ToJson()));
                AgentBridgeMod.Log("advance stopped: " + stop.Because + " at tick " + stop.AtTick);
            }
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
                answerNow(ToolResult.Done(stopped.ToJson()));
            }
            Current = this;
            lastGame = Verse.Current.Game;
            if (run == null)
            {
                events.Add(Find.TickManager.TicksGame, "game_loaded", "a game was loaded");
            }
        }

        private void RecordDiffs(Observation now)
        {
            long tick = now.Tick;
            foreach (ColonistSeen colonist in now.Colonists)
            {
                string key = colonist.Id + "|" + colonist.Name;
                string state = colonist.Downed + "|" + colonist.MentalState + "|" + colonist.Injuries.Count;
                if (colonistState.TryGetValue(key, out string previous) && previous != state)
                {
                    bool wasDowned = previous.Split('|')[0] == "True";
                    if (colonist.Downed && !wasDowned)
                    {
                        events.Add(tick, "downed", colonist.Name + " is downed", colonist.Id);
                    }
                    bool hadBreak = previous.Split('|')[1] != "";
                    if (colonist.MentalState != null && !hadBreak)
                    {
                        events.Add(tick, "mental_break", colonist.Name + " started " + colonist.MentalState, colonist.Id);
                    }
                    if (colonist.MentalState == null && hadBreak)
                    {
                        events.Add(tick, "mental_break_ended", colonist.Name + " ended the mental break", colonist.Id);
                    }
                    if (colonist.Injuries.Count > int.Parse(previous.Split('|')[2]))
                    {
                        InjurySeen? newest = colonist.Injuries.LastOrDefault();
                        events.Add(tick, "injury", colonist.Name + " has a new injury: " + (newest?.Label ?? "injury"), colonist.Id);
                    }
                }
                colonistState[key] = state;
            }
            foreach (HostileSeen hostile in now.Hostiles)
            {
                if (hostileIds.Add(hostile.Id))
                {
                    events.Add(tick, "new_hostile", hostile.Label + " is hostile (" + hostile.Why + ")", hostile.Id);
                }
                if (hostile.Why == "manhunter" && manhunterIds.Add(hostile.Id))
                {
                    events.Add(tick, "mental_break", hostile.Label + " went manhunter", hostile.Id);
                }
            }
            int fires = now.Fires?.Count ?? fireCells;
            if (fires > fireCells)
            {
                events.Add(tick, "fire", fires - fireCells + " new fire cell(s) on the map");
            }
            fireCells = fires;
        }

        private void RecordLetters()
        {
            try
            {
                foreach (IArchivable archivable in Find.Archive.ArchivablesListForReading)
                {
                    string key = archivable.CreatedTicksGame + "|" + archivable.ArchivedLabel;
                    if (archiveSeen.Add(key))
                    {
                        lettersSinceScan++;
                        events.Add(archivable.CreatedTicksGame, "letter", archivable.ArchivedLabel);
                    }
                }
            }
            catch (Exception failed)
            {
                AgentBridgeMod.Log("letter scan failed: " + failed.Message);
            }
        }

        private static double Now()
        {
            return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }
    }
}
