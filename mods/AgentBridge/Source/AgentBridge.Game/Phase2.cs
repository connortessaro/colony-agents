using System;
using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using RimWorld;
using Verse;

namespace AgentBridge.Game
{
    // Readers for the phase-2 observe tools: pawn, compare_pawns and
    // find_things. All run on the main thread inside the pump.
    public static class Phase2
    {
        public static ToolResult PawnDetail(Json arguments, IEnumerable<ColonistRecord> colonists)
        {
            string id = arguments.TextOrNull("id") ?? "";
            ColonistRecord? pawn = colonists.FirstOrDefault(record => record.Id == id);
            if (pawn == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NotFound, "No colonist has id " + id + ".", "Call snapshot and read the ids."));
            }
            Json body = SnapshotReply.Colonist(pawn);
            body.Set("bloodLoss", pawn.BloodLossFraction);
            body.Set("injuries", Json.List(pawn.Injuries.Select(injury => Json.Object(
                ("part", injury.Part),
                ("label", injury.Label),
                ("severity", Facts.Round(injury.Severity, 2)),
                ("bleeding", injury.Bleeding),
                ("tended", injury.Tended)))));
            body.Set("skills", Json.Object(pawn.Skills.Select(pair => (pair.Key, (Json)Facts.Round(pair.Value, 0))).ToArray()));
            body.Set("work", Json.Object(pawn.Work.Select(pair => (pair.Key, (Json)pair.Value)).ToArray()));
            return ToolResult.Done(body);
        }

        public static ToolResult ComparePawns(Json arguments, IEnumerable<ColonistRecord> colonists, IEnumerable<FighterSeen> hostiles)
        {
            string idA = arguments.TextOrNull("a") ?? "";
            string idB = arguments.TextOrNull("b") ?? "";
            if (idA == idB)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NotInList, "a and b are the same pawn (" + idA + ").", "Pick two different pawns."));
            }
            ColonistRecord? recordA = colonists.FirstOrDefault(record => record.Id == idA);
            ColonistRecord? recordB = colonists.FirstOrDefault(record => record.Id == idB);
            FighterSeen? hostileA = hostiles.FirstOrDefault(record => record.Id == idA);
            FighterSeen? hostileB = hostiles.FirstOrDefault(record => record.Id == idB);
            if (recordA == null && hostileA == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NotFound, "No pawn has id " + idA + ".", "Call snapshot and read the ids."));
            }
            if (recordB == null && hostileB == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NotFound, "No pawn has id " + idB + ".", "Call snapshot and read the ids."));
            }
            double cells = Facts.Cells(
                recordA?.X ?? hostileA!.X, recordA?.Z ?? hostileA!.Z,
                recordB?.X ?? hostileB!.X, recordB?.Z ?? hostileB!.Z);
            FighterSeen a = recordA != null ? ToFighter(recordA) : hostileA!;
            FighterSeen b = recordB != null ? ToFighter(recordB) : hostileB!;
            return ToolResult.Done(FightEstimate.Compare(a, b, cells));
        }

        private static FighterSeen ToFighter(ColonistRecord record)
        {
            return new FighterSeen
            {
                Id = record.Id,
                MoveSpeedCellsPerSecond = record.MoveSpeedCellsPerSecond,
                HealthFraction = record.HealthFraction,
                HoursToBleedOut = Facts.HoursToBleedOut(record.TicksUntilBleedOut),
                WeaponLabel = record.WeaponLabel,
                RangeCells = record.WeaponRangeCells,
                RangedDamagePerSecond = record.RangedDamagePerSecond,
                MeleeDamagePerSecond = record.MeleeDamagePerSecond,
            };
        }

        public static ToolResult FindThings(Json arguments)
        {
            string kind = arguments.TextOrNull("kind") ?? "item";
            string? def = arguments.TextOrNull("def");
            double? x = arguments.NumberOrNull("x");
            double? z = arguments.NumberOrNull("z");
            double radius = arguments.NumberOrNull("radius") ?? 40;
            string? faction = arguments.TextOrNull("faction");
            bool forbiddenOnly = arguments.NumberOrNull("forbiddenOnly") == 1 || arguments.Get("forbidden")?.AsBool == true;
            int limit = (int)(arguments.NumberOrNull("limit") ?? 50);

            Map map = Find.CurrentMap;
            if (map == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No map is loaded.", "Load a save first."));
            }
            Faction player = Faction.OfPlayer;
            var things = new List<Json>();
            int total = 0;

            void AddThing(Thing thing, string? label = null, double? cells = null)
            {
                if (def != null && thing.def.defName != def && thing.def.label != def)
                {
                    return;
                }
                if (x.HasValue && z.HasValue && Facts.Cells(thing.Position.x, thing.Position.z, (int)x.Value, (int)z.Value) > radius)
                {
                    return;
                }
                bool forbidden = thing.IsForbidden(player);
                if (forbiddenOnly && !forbidden)
                {
                    return;
                }
                total++;
                if (things.Count >= limit)
                {
                    return;
                }
                things.Add(Json.Object(
                    ("id", thing.ThingID),
                    ("label", label ?? thing.Label),
                    ("def", thing.def.defName),
                    ("x", thing.Position.x),
                    ("z", thing.Position.z),
                    ("cells", cells.HasValue ? Facts.Round(cells.Value, 1) : Json.Null),
                    ("forbidden", forbidden),
                    ("count", thing.stackCount)));
            }

            if (kind == "pawn")
            {
                foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
                {
                    if (faction == "player" && !pawn.IsColonist) continue;
                    if (faction == "hostile" && !pawn.HostileTo(player)) continue;
                    if (faction == "none" && pawn.Faction != null) continue;
                    double? cells = x.HasValue && z.HasValue ? Facts.Cells(pawn.Position.x, pawn.Position.z, (int)x.Value, (int)z.Value) : (double?)null;
                    AddThing(pawn, pawn.LabelShort, cells);
                }
            }
            else
            {
                foreach (Thing thing in map.listerThings.AllThings)
                {
                    if (kind == "corpse" && thing is not Corpse) continue;
                    if (kind == "plant" && thing is not Plant) continue;
                    if (kind == "building" && thing.def.building == null) continue;
                    if (kind == "item" && (thing is Corpse || thing is Plant || thing is Building || thing.def.building != null)) continue;
                    if (faction == "player" && thing.Faction != player) continue;
                    if (faction == "hostile" && (thing.Faction == null || !thing.Faction.HostileTo(player))) continue;
                    if (faction == "none" && thing.Faction != null) continue;
                    AddThing(thing);
                }
            }

            return ToolResult.Done(Json.Object(
                ("things", Json.List(things)),
                ("more", Math.Max(0, total - things.Count))));
        }
    }
}
