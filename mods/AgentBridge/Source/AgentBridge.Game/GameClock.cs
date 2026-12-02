using AgentBridge.Core;
using Verse;

namespace AgentBridge.Game
{
    public sealed class GameClock : IGameClock
    {
        public static readonly GameClock Instance = new GameClock();

        public bool SpeedPaused => Find.TickManager.CurTimeSpeed == TimeSpeed.Paused;

        public bool ForcePaused => Find.TickManager.ForcePaused;

        public void PauseSpeed()
        {
            Find.TickManager.Pause();
            if (SpeedPaused)
            {
                TickWatcher.NoteAgentPause();
            }
        }
    }
}
