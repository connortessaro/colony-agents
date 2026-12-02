using AgentBridge.Core;
using Xunit;

public class PausingTests
{
    private sealed class FakeClock : IGameClock
    {
        public bool SpeedPaused { get; set; }

        public bool ForcePaused { get; set; }

        public bool Paused => SpeedPaused || ForcePaused;

        public void PauseSpeed()
        {
            SpeedPaused = true;
        }
    }

    private static FakeClock DialogOverRunningSpeed() => new FakeClock { SpeedPaused = false, ForcePaused = true };

    [Fact]
    public void ClosingADialogOverARunningSpeedLeavesTheGamePaused()
    {
        FakeClock clock = DialogOverRunningSpeed();

        bool pausedAgain = Pausing.CloseWindowAndStayPaused(clock, () => clock.ForcePaused = false);

        Assert.True(clock.Paused);
        Assert.True(pausedAgain);
    }

    [Fact]
    public void ClosingADialogOverAPausedSpeedChangesNothing()
    {
        var clock = new FakeClock { SpeedPaused = true, ForcePaused = true };

        bool pausedAgain = Pausing.CloseWindowAndStayPaused(clock, () => clock.ForcePaused = false);

        Assert.True(clock.Paused);
        Assert.False(pausedAgain);
    }

    [Fact]
    public void ClosingAWindowWhileTimeRunsDoesNotPause()
    {
        var clock = new FakeClock { SpeedPaused = false, ForcePaused = false };

        Pausing.CloseWindowAndStayPaused(clock, () => { });

        Assert.False(clock.Paused);
    }

    [Fact]
    public void PausingUnderADialogStopsTheSpeedSoClosingTheDialogLaterKeepsTimeStill()
    {
        FakeClock clock = DialogOverRunningSpeed();

        bool changed = Pausing.PauseTheSpeed(clock);
        clock.ForcePaused = false;

        Assert.True(changed);
        Assert.True(clock.Paused);
    }

    [Fact]
    public void PausingAPausedSpeedReportsNoChange()
    {
        var clock = new FakeClock { SpeedPaused = true };

        Assert.False(Pausing.PauseTheSpeed(clock));
    }
}
