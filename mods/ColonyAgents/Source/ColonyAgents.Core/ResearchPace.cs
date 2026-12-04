namespace ColonyAgents.Core
{
    public sealed class ResearchPace
    {
        public const int TicksPerDay = 60000;
        public const int LeastTicksWatched = TicksPerDay / 2;

        private string watchedProject = "";
        private double doneWhenFirstSeen;
        private int tickWhenFirstSeen;

        public double? DaysLeft(string project, double doneFraction, int tick)
        {
            if (project != watchedProject || doneFraction < doneWhenFirstSeen)
            {
                watchedProject = project;
                doneWhenFirstSeen = doneFraction;
                tickWhenFirstSeen = tick;
                return null;
            }
            int ticksWatched = tick - tickWhenFirstSeen;
            if (ticksWatched < LeastTicksWatched)
                return null;
            double donePerDay = (doneFraction - doneWhenFirstSeen) * TicksPerDay / ticksWatched;
            if (donePerDay <= 0)
                return null;
            return (1 - doneFraction) / donePerDay;
        }
    }
}
