using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public abstract record ColonyProject : ColonistAction;

    public sealed record PlacedProject(int PlacerId, string Placer, string Action, int Tick);

    public sealed record SharedProject(string Placer, string Action, int HoursAgo);

    public sealed class SharedProjects
    {
        public const int MostShown = 8;
        public const int TicksRemembered = GameTime.TicksPerDay;

        private readonly List<PlacedProject> placed;

        public SharedProjects(IEnumerable<PlacedProject>? saved = null)
        {
            placed = (saved ?? Enumerable.Empty<PlacedProject>()).ToList();
        }

        public IReadOnlyList<PlacedProject> Placed => placed;

        public void Add(PlacedProject project)
        {
            placed.RemoveAll(earlier => (earlier.PlacerId == project.PlacerId && earlier.Action == project.Action) || !Recent(earlier, project.Tick));
            placed.Add(project);
        }

        public IReadOnlyList<SharedProject> ByOthers(int colonistId, int nowTick)
        {
            return placed
                .Where(project => project.PlacerId != colonistId && Recent(project, nowTick))
                .OrderByDescending(project => project.Tick)
                .Take(MostShown)
                .Select(project => new SharedProject(project.Placer, project.Action, (nowTick - project.Tick) / GameTime.TicksPerHour))
                .ToList();
        }

        private static bool Recent(PlacedProject project, int nowTick)
        {
            return nowTick - project.Tick < TicksRemembered;
        }
    }
}
