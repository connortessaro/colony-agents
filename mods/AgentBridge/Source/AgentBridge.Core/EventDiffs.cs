using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public sealed class DiffInput
    {
        public string Id = "";
        public string Name = "";
        public bool Downed;
        public string? MentalState;
        public int InjuryCount;
    }

    // Pure tick-diff rules: state A vs state B produces the events that
    // happened between the ticks. Table-tested in Core; the game calls it.
    public static class EventDiffs
    {
        public static List<(long Tick, string Kind, string Text, string PawnId)> ColonistEvents(
            long tick,
            IReadOnlyDictionary<string, DiffInput> before,
            IEnumerable<DiffInput> now)
        {
            var events = new List<(long, string, string, string)>();
            foreach (DiffInput colonist in now)
            {
                if (!before.TryGetValue(colonist.Id + "|" + colonist.Name, out DiffInput? previous))
                {
                    continue;
                }
                if (colonist.Downed && !previous.Downed)
                {
                    events.Add((tick, "downed", colonist.Name + " is downed", colonist.Id));
                }
                if (colonist.MentalState != null && previous.MentalState == null)
                {
                    events.Add((tick, "mental_break", colonist.Name + " started " + colonist.MentalState, colonist.Id));
                }
                if (colonist.MentalState == null && previous.MentalState != null)
                {
                    events.Add((tick, "mental_break_ended", colonist.Name + " ended the mental break", colonist.Id));
                }
                if (colonist.InjuryCount > previous.InjuryCount)
                {
                    events.Add((tick, "injury", colonist.Name + " has a new injury", colonist.Id));
                }
            }
            return events;
        }

        public static List<(long Tick, string Kind, string Text, string PawnId)> HostileEvents(
            long tick,
            IReadOnlyCollection<string> beforeIds,
            IEnumerable<(string Id, string Label, string Why)> now)
        {
            var events = new List<(long, string, string, string)>();
            foreach ((string Id, string Label, string Why) hostile in now)
            {
                if (!beforeIds.Contains(hostile.Id))
                {
                    events.Add((tick, "new_hostile", hostile.Label + " is hostile (" + hostile.Why + ")", hostile.Id));
                }
                if (hostile.Why == "manhunter")
                {
                    events.Add((tick, "mental_break", hostile.Label + " went manhunter", hostile.Id));
                }
            }
            return events;
        }

        public static (long Tick, string Kind, string Text)? FireEvent(long tick, int beforeCells, int nowCells)
        {
            return nowCells > beforeCells ? (tick, "fire", nowCells - beforeCells + " new fire cell(s) on the map") : null;
        }

        public static Dictionary<string, DiffInput> ToStateMap(IEnumerable<ColonistSeen> colonists)
        {
            var map = new Dictionary<string, DiffInput>();
            foreach (ColonistSeen colonist in colonists)
            {
                map[colonist.Id + "|" + colonist.Name] = new DiffInput
                {
                    Id = colonist.Id,
                    Name = colonist.Name,
                    Downed = colonist.Downed,
                    MentalState = colonist.MentalState,
                    InjuryCount = colonist.Injuries.Count,
                };
            }
            return map;
        }

        public static Dictionary<string, DiffInput> ToStateMap(IEnumerable<ColonistRecord> colonists)
        {
            var map = new Dictionary<string, DiffInput>();
            foreach (ColonistRecord colonist in colonists)
            {
                map[colonist.Id + "|" + colonist.Name] = new DiffInput
                {
                    Id = colonist.Id,
                    Name = colonist.Name,
                    Downed = colonist.Downed,
                    MentalState = colonist.MentalState,
                    InjuryCount = colonist.Injuries.Count,
                };
            }
            return map;
        }
    }
}
