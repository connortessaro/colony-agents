using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public sealed class BridgeEvent
    {
        public long Seq;
        public long Tick;
        public string Kind = "";
        public string Text = "";
        public string? PawnId;
        public Json ToJson()
        {
            var fields = new List<(string, Json)>
            {
                ("seq", Seq),
                ("tick", Tick),
                ("kind", Kind),
            };
            if (PawnId != null)
            {
                fields.Add(("pawnId", PawnId));
            }
            fields.Add(("text", Text));
            return Json.Object(fields.ToArray());
        }
    }

    // Keeps the last MaxEvents events with one-way sequence numbers. A save
    // load does not reset the counter; the caller adds a game_loaded event so
    // the agent sees that the world changed.
    public sealed class EventStore
    {
        public const int MaxEvents = 5000;

        private readonly object gate = new object();
        private readonly Queue<BridgeEvent> events = new Queue<BridgeEvent>();
        private long lastSeq;

        public long LastSeq
        {
            get
            {
                lock (gate)
                {
                    return lastSeq;
                }
            }
        }

        // Returns the event, or null when it is a duplicate of the newest one.
        public BridgeEvent Add(long tick, string kind, string text, string? pawnId = null)
        {
            lock (gate)
            {
                if (events.Count > 0 && events.Last().Kind == kind && events.Last().Text == text)
                {
                    return null;
                }
                lastSeq += 1;
                var entry = new BridgeEvent { Seq = lastSeq, Tick = tick, Kind = kind, Text = text, PawnId = pawnId };
                events.Enqueue(entry);
                while (events.Count > MaxEvents)
                {
                    events.Dequeue();
                }
                return entry;
            }
        }

        // since is exclusive: events after that sequence number. missed counts
        // the events that fell out of the ring, never hidden.
        public (List<BridgeEvent> Events, int Missed) Since(long since, string[]? kinds, string? pawnId, int limit)
        {
            lock (gate)
            {
                long oldest = events.Count > 0 ? events.Peek().Seq : lastSeq + 1;
                int missed = since > 0 && since < oldest - 1 ? (int)Math.Min(int.MaxValue, oldest - 1 - since) : 0;
                var matched = events.Where(entry => entry.Seq > since)
                    .Where(entry => kinds == null || kinds.Length == 0 || kinds.Contains(entry.Kind))
                    .Where(entry => pawnId == null || entry.PawnId == pawnId)
                    .Take(limit <= 0 ? 100 : limit)
                    .ToList();
                return (matched, missed);
            }
        }
    }
}
