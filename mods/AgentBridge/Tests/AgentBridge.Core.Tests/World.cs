using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;

public static class World
{
    public static ColonistSeen Colonist(string name, int x = 100, int z = 100, bool downed = false, string? mentalState = null, int? jobId = 1, int ticksUntilBleedOut = int.MaxValue, params InjurySeen[] injuries)
    {
        return new ColonistSeen
        {
            Id = "Human" + name,
            Name = name,
            X = x,
            Z = z,
            Downed = downed,
            MentalState = mentalState,
            JobId = jobId,
            JobText = jobId == null ? null : "job " + jobId,
            TicksUntilBleedOut = ticksUntilBleedOut,
            Injuries = injuries.ToList(),
        };
    }

    public static InjurySeen Injury(int id, double severity)
    {
        return new InjurySeen { Id = id, Label = "Cut", Part = "left leg", Severity = severity };
    }

    public static HostileSeen Raider(string id, int x = 150, int z = 100, bool downed = false)
    {
        return new HostileSeen { Id = id, Label = id, Kind = "raider", Why = "faction", X = x, Z = z, Downed = downed, MoveSpeedCellsPerSecond = 4.31 };
    }

    public static HostileSeen Manhunter(string id, int x = 160, int z = 100)
    {
        return new HostileSeen { Id = id, Label = "Muffalo", Kind = "animal", Why = "manhunter", X = x, Z = z, MoveSpeedCellsPerSecond = 4.2 };
    }

    public static Observation At(long tick, IEnumerable<ColonistSeen> colonists, IEnumerable<HostileSeen>? hostiles = null, IEnumerable<LetterSeen>? letters = null)
    {
        return new Observation
        {
            Tick = tick,
            Colonists = colonists.ToList(),
            Hostiles = (hostiles ?? new HostileSeen[0]).ToList(),
            Letters = (letters ?? new LetterSeen[0]).ToList(),
            Fires = new List<SpotSeen>(),
            Beds = new List<SpotSeen>(),
            Food = new FoodSeen { Nutrition = 100, Eaters = 2 },
        };
    }

    public static Observation At(long tick, params HostileSeen[] hostiles)
    {
        return At(tick, new[] { Colonist("Smith") }, hostiles);
    }

    public static StopRule Rule(string kind, string arguments = "{}")
    {
        return StopKinds.Create(kind, JsonReader.Parse(arguments));
    }
}
