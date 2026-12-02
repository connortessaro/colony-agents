using System;
using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using RimWorld;
using Verse;

namespace AgentBridge.Game
{
    // Readers for the phase-2 observe tools: map_view, pawn, compare_pawns,
    // find_things. All run on the main thread inside the pump.
    public static class Phase2
    {
        public static ToolResult MapView(Json arguments)
        {
            int x = (int)(arguments.Get("x")?.AsNumber ?? 0);
            int z = (int)(arguments.Get("z")?.AsNumber ?? 0);
            int radius = (int)(arguments.NumberOrNull("radius") ?? 8);
            Map map = Find.CurrentMap;
            if (map == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No map is loaded.", "Load a save first."));
            }

            int firstX = Math.Max(0, x - radius);
            int topZ = Math.Max(0, z - radius);
            int width = Math.Min(x + radius, map.Size.x - 1) - firstX + 1;
            int height = Math.Min(z + radius, map.Size.z - 1) - topZ + 1;

            var baseMarks = new Dictionary<string, string>();
            var doors = new List<MapDoor>();
            var traps = new List<MapTrap>();
            var doorByCell = new Dictionary<string, Building_Door>();

            foreach (Thing thing in map.listerThings.AllThings)
            {
                if (thing.Position.x < firstX || thing.Position.x > firstX + width - 1 || thing.Position.z < topZ || thing.Position.z > topZ + height - 1)
                {
                    continue;
                }
                string cell = thing.Position.x + "," + thing.Position.z;
                if (thing is Building_Door door)
                {
                    baseMarks[cell] = "D";
                    doorByCell[cell] = door;
                    doors.Add(new MapDoor { Id = door.ThingID, X = door.Position.x, Z = door.Position.z, ForbiddenToColonists = door.IsForbidden(Faction.OfPlayer) });
                }
                else if (thing is Building_Trap trap)
                {
                    baseMarks[cell] = "^";
                    traps.Add(new MapTrap { Id = trap.ThingID, X = trap.Position.x, Z = trap.Position.z });
                }
                else if (thing.def == ThingDefOf.Fire)
                {
                    baseMarks[cell] = "F";
                }
                else if (thing is Building_Bed && !baseMarks.ContainsKey(cell))
                {
                    baseMarks[cell] = "b";
                }
                else if (thing.def.building != null && thing.def.building.isWall)
                {
                    baseMarks[cell] = "#";
                }
            }
            foreach (MapDoor door in doors)
            {
                FillDoorSide(door, map, inside: true);
                FillDoorSide(door, map, inside: false);
            }
            foreach (MapTrap trap in traps)
            {
                trap.OnColonistPath = NeighborCells(trap.X, trap.Z).Any(cell => doorByCell.ContainsKey(cell.X + "," + cell.Z));
            }

            var pawns = new List<MapPawnMark>();
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn.Position.x < firstX || pawn.Position.x > firstX + width - 1 || pawn.Position.z < topZ || pawn.Position.z > topZ + height - 1)
                {
                    continue;
                }
                string mark = ".";
                if (pawn.IsColonist)
                {
                    mark = "@";
                }
                else if (pawn.HostileTo(Faction.OfPlayer))
                {
                    mark = "!";
                }
                else if (!pawn.RaceProps.Humanlike)
                {
                    mark = "&";
                }
                pawns.Add(new MapPawnMark { Mark = mark, Id = Readers.PawnId(pawn), X = pawn.Position.x, Z = pawn.Position.z, Drafted = pawn.Drafted });
            }

            return ToolResult.Done(MapDraw.Draw(baseMarks, firstX, topZ, width, height, pawns, doors, traps));
        }

        private static void FillDoorSide(MapDoor door, Map map, bool inside)
        {
            foreach ((int x, int z) in NeighborCells(door.X, door.Z))
            {
                var region = map.regionGrid.GetRegionAt_NoRebuild_InvalidAllowed(new IntVec3(x, 0, z));
                if (region == null)
                {
                    continue;
                }
                Room? room = region.Room;
                bool looksInside = room != null && !room.PsychologicallyOutdoors;
                if (inside && looksInside && door.InsideX < 0)
                {
                    door.InsideX = x;
                    door.InsideZ = z;
                }
                if (!inside && !looksInside && door.OutsideX < 0)
                {
                    door.OutsideX = x;
                    door.OutsideZ = z;
                }
            }
        }

        private static IEnumerable<(int X, int Z)> NeighborCells(int x, int z)
        {
            yield return (x + 1, z);
            yield return (x - 1, z);
            yield return (x, z + 1);
            yield return (x, z - 1);
        }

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
                ("severity", Facts.Round(injury.Severity, 2))))));
            body.Set("skills", Json.Object(pawn.Skills.Select(pair => (pair.Key, (Json)Facts.Round(pair.Value, 0))).ToArray()));
            body.Set("work", Json.Object(pawn.Work.Select(pair => (pair.Key, (Json)pair.Value)).ToArray()));
            return ToolResult.Done(body);
        }

        public static ToolResult ComparePawns(Json arguments, IEnumerable<ColonistRecord> colonists)
        {
            string idA = arguments.TextOrNull("a") ?? "";
            string idB = arguments.TextOrNull("b") ?? "";
            ColonistRecord? recordA = colonists.FirstOrDefault(record => record.Id == idA);
            ColonistRecord? recordB = colonists.FirstOrDefault(record => record.Id == idB);
            if (recordA == null || recordB == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NotFound, "Missing colonist: " + (recordA == null ? idA : idB) + ".", "Call snapshot and read the ids."));
            }
            double cells = Facts.Cells(recordA.X, recordA.Z, recordB.X, recordB.Z);
            var a = ToFighter(recordA);
            var b = ToFighter(recordB);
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
