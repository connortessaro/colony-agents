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
    // fires, and answers the waiting advance call.
    public class TickWatcher : GameComponent
    {
        private AdvanceRun? run;
        private Action<ToolResult>? answer;
        private long lastTick = -1;
        private bool pausedByAgent;
        private Verse.Game? lastGame;

        public static TickWatcher? Current { get; private set; }

        public TickWatcher(Verse.Game game)
        {
            Current = this;
        }

        public static bool PausedByAgent => Current != null && Current.pausedByAgent;

        public static void NoteAgentPause()
        {
            if (Current != null)
            {
                Current.pausedByAgent = true;
            }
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
                AdvanceStop replaced = run.Stop(StopReason.Replaced, Find.TickManager.TicksGame, RealSeconds(), Json.Object());
                answer(ToolResult.Done(replaced.ToJson()));
            }
            run = newRun;
            answer = whenStopped;
            lastTick = -1;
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
            AdvanceStop stopped = run.Stop(because, Find.TickManager.TicksGame, RealSeconds(), Json.Object());
            Action<ToolResult> answerNow = answer;
            run = null;
            answer = null;
            answerNow(ToolResult.Done(stopped.ToJson()));
        }

        public bool IsRunning => run != null;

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

            AdvanceStop? stop = active.OnTick(now, RealSeconds());
            if (stop == null)
            {
                FrameSeen frame = new FrameSeen
            {
                GameChanged = Verse.Current.Game != lastGame,
                Dialog = Readers.ReadDialogs().FirstOrDefault(),
                PausedBySomeoneElse = Find.TickManager.Paused && !pausedByAgent,
            };
                stop = active.OnFrame(frame, tick, RealSeconds(), () => Readers.ReadObservation(Find.TickManager.TicksGame, Sections.All));
            }
            if (stop != null)
            {
                run = null;
                answer = null;
                PauseForAdvance();
                answerNow(ToolResult.Done(stop.ToJson()));
                AgentBridgeMod.Log("advance stopped: " + stop.Because + " at tick " + stop.AtTick);
            }
        }

        public override void FinalizeInit()
        {
            // A save load or a new game while an advance runs ends it.
            if (run != null && answer != null)
            {
                AdvanceStop stopped = run.Stop(StopReason.GameUnloaded, Find.TickManager.TicksGame, RealSeconds(), Json.Object());
                Action<ToolResult> answerNow = answer;
                run = null;
                answer = null;
                answerNow(ToolResult.Done(stopped.ToJson()));
            }
            Current = this;
        }

        private static void PauseForAdvance()
        {
            if (!Find.TickManager.Paused)
            {
                SetPausedByAgent(true);
                Find.TickManager.Pause();
            }
        }

        private static double RealSeconds()
        {
            return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }
    }
}
