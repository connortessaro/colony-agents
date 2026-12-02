using System;

namespace AgentBridge.Core
{
    public interface IGameClock
    {
        bool SpeedPaused { get; }

        bool ForcePaused { get; }

        void PauseSpeed();
    }

    public static class Pausing
    {
        public static bool PauseTheSpeed(IGameClock clock)
        {
            if (clock.SpeedPaused)
            {
                return false;
            }
            clock.PauseSpeed();
            return true;
        }

        public static bool CloseWindowAndStayPaused(IGameClock clock, Action closeWindow)
        {
            bool pausedBefore = clock.SpeedPaused || clock.ForcePaused;
            closeWindow();
            if (!pausedBefore)
            {
                return false;
            }
            return PauseTheSpeed(clock);
        }
    }
}
