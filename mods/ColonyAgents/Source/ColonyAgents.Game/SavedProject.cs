using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public sealed class SavedProject : IExposable
    {
        public int PlacerId;
        public string Placer = "";
        public string Action = "";
        public int Tick;

        public static SavedProject From(PlacedProject project)
        {
            return new SavedProject { PlacerId = project.PlacerId, Placer = project.Placer, Action = project.Action, Tick = project.Tick };
        }

        public PlacedProject ToProject()
        {
            return new PlacedProject(PlacerId, Placer ?? "", Action ?? "", Tick);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref PlacerId, "placerId");
            Scribe_Values.Look(ref Placer, "placer", "");
            Scribe_Values.Look(ref Action, "action", "");
            Scribe_Values.Look(ref Tick, "tick");
        }
    }
}
