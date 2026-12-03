using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgentBridge.Core;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace AgentBridge.Game
{
    public static class CaravanTools
    {
        public static ToolResult Caravan(Json arguments)
        {
            bool status = arguments.Get("status")?.AsBool ?? false;
            bool form = arguments.Get("form")?.AsBool ?? false;
            bool enter = arguments.Get("enter")?.AsBool ?? false;
            int? moveTo = (int?)arguments.NumberOrNull("moveTo");
            if (status)
            {
                return Status();
            }
            Caravan? caravan = PlayerCaravan();
            if (form && !moveTo.HasValue)
            {
                return FormAtCurrentTile();
            }
            if (enter)
            {
                return caravan == null
                    ? ToolResult.Refused(CaravanRules.NoCaravan())
                    : Camp(caravan);
            }
            if (moveTo.HasValue)
            {
                return caravan == null ? FormAndMove(moveTo.Value) : MoveTo(caravan, moveTo.Value);
            }
            if (caravan != null)
            {
                return ToolResult.Done(CaravanRules.StatusReply(ReadCaravan(caravan)));
            }
            return ToolResult.Refused(CaravanRules.NoCaravan());
        }

        private static ToolResult Status()
        {
            Caravan? caravan = PlayerCaravan();
            if (caravan == null)
            {
                return ToolResult.Refused(CaravanRules.NoCaravan());
            }
            return ToolResult.Done(CaravanRules.StatusReply(ReadCaravan(caravan)));
        }

        private static ToolResult FormAtCurrentTile()
        {
            Map? map = Find.CurrentMap;
            if (map == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No map is loaded.", "Load a save first."));
            }
            List<Pawn> colonists = StandingColonists(map);
            if (colonists.Count == 0)
            {
                return ToolResult.Refused(CaravanRules.NoColonists());
            }
            Caravan caravan = CaravanExitMapUtility.ExitMapAndCreateCaravan(
                colonists, Faction.OfPlayer, map.Tile, map.Tile, map.Tile, sendMessage: false);
            return ToolResult.Done(CaravanRules.FormedReply(ReadCaravan(caravan), moved: false, null));
        }

        private static ToolResult FormAndMove(int destinationTileId)
        {
            Map? map = Find.CurrentMap;
            if (map == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No map is loaded.", "Load a save first."));
            }
            if (destinationTileId < 0 || destinationTileId >= Find.WorldGrid.TilesCount)
            {
                return ToolResult.Refused(CaravanRules.UnknownDestination(destinationTileId));
            }
            List<Pawn> colonists = StandingColonists(map);
            if (colonists.Count == 0)
            {
                return ToolResult.Refused(CaravanRules.NoColonists());
            }
            PlanetTile destination = Find.WorldGrid[destinationTileId].tile;
            Caravan caravan = CaravanExitMapUtility.ExitMapAndCreateCaravan(
                colonists, Faction.OfPlayer, map.Tile, destination, destination, sendMessage: false);
            caravan.pather.StartPath(destination, new CaravanArrivalAction_Enter(), repathImmediately: false, resetPauseStatus: true);
            return ToolResult.Done(CaravanRules.FormedReply(ReadCaravan(caravan), moved: true, destinationTileId));
        }

        private static ToolResult MoveTo(Caravan caravan, int destinationTileId)
        {
            if (destinationTileId < 0 || destinationTileId >= Find.WorldGrid.TilesCount)
            {
                return ToolResult.Refused(CaravanRules.UnknownDestination(destinationTileId));
            }
            PlanetTile destination = Find.WorldGrid[destinationTileId].tile;
            caravan.pather.StartPath(destination, new CaravanArrivalAction_Enter(), repathImmediately: false, resetPauseStatus: true);
            return ToolResult.Done(CaravanRules.MoveReply(ReadCaravan(caravan), destinationTileId));
        }

        private static ToolResult Camp(Caravan caravan)
        {
            CaravanSeen before = ReadCaravan(caravan);
            MapParent? camp = Find.WorldObjects.AllWorldObjects
                .OfType<MapParent>()
                .FirstOrDefault(worldObject => worldObject.Tile.tileId == caravan.Tile.tileId);
            if (camp == null)
            {
                AbandonDistantCamp();
                SettleInEmptyTileUtility.SetupCamp(caravan);
                camp = Find.WorldObjects.AllWorldObjects
                    .OfType<MapParent>()
                    .FirstOrDefault(worldObject => worldObject.Tile.tileId == caravan.Tile.tileId);
            }
            if (camp == null)
            {
                bool canCreate = SettleInEmptyTileUtility.CanCreateMapAt(caravan.Tile, false);
                int camps = Find.WorldObjects.AllWorldObjects.OfType<MapParent>().Count(worldObject => worldObject is Camp);
                string nearby = string.Join("; ", Find.WorldObjects.AllWorldObjects
                    .Where(worldObject => worldObject.Tile.tileId == caravan.Tile.tileId)
                    .Select(worldObject => worldObject.GetType().Name + " " + worldObject.Label));
                return ToolResult.Refused(new Refusal(
                    RefusalCode.RefusedByGame,
                    "The game did not create a camp on tile " + caravan.Tile.tileId + ".",
                    "CanCreateMapAt says " + canCreate + "; camps on the planet: " + camps
                    + (nearby.Length == 0 ? "; nothing else on the tile." : "; on the tile: " + nearby + ".")));
            }
            caravan.pather.StartPath(caravan.Tile, new CaravanArrivalAction_Enter(camp), repathImmediately: false, resetPauseStatus: true);
            return ToolResult.Done(CaravanRules.EnterReply(before));
        }

        private static void AbandonDistantCamp()
        {
            MapParent? oldCamp = Find.WorldObjects.AllWorldObjects
                .OfType<MapParent>()
                .FirstOrDefault(worldObject => worldObject is Camp);
            if (oldCamp == null)
            {
                return;
            }
            MethodInfo? abandon = typeof(SettlementAbandonUtility).GetMethod("Abandon", BindingFlags.Static | BindingFlags.NonPublic);
            abandon?.Invoke(null, new object[] { oldCamp });
        }

        private static List<Pawn> StandingColonists(Map map)
        {
            return map.mapPawns.FreeColonists.Where(pawn => !pawn.Downed && !pawn.Dead).ToList();
        }

        private static Caravan? PlayerCaravan()
        {
            return Find.WorldObjects.Caravans.FirstOrDefault(caravan => caravan.Faction == Faction.OfPlayer);
        }

        private static CaravanSeen ReadCaravan(Caravan caravan)
        {
            CaravanSeen seen = new CaravanSeen
            {
                Id = caravan.ID,
                Tile = caravan.Tile.tileId,
                HasDestination = caravan.pather.Destination.Valid,
                DestinationTile = caravan.pather.Destination.tileId,
                Paused = caravan.pather.Paused,
                Pawns = caravan.PawnsListForReading.Select(pawn => pawn.LabelShort).ToList(),
                FoodDays = caravan.DaysWorthOfFood.Item1,
            };
            return seen;
        }
    }
}
