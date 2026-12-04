using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record ColonistFacts(string Name, int Age, int CellX, int CellZ, string CurrentJob, IReadOnlyList<NeedReading> Needs);
}
