using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public sealed class CaravanSeen
    {
        public int Id;
        public int Tile;
        public int DestinationTile;
        public bool HasDestination;
        public bool Paused;
        public List<string> Pawns = new List<string>();
        public double FoodDays;
    }

    public static class CaravanRules
    {
        public static Refusal NoCaravan()
        {
            return new Refusal(
                RefusalCode.NotNow,
                "No player caravan exists.",
                "Call with form to leave the map and form one, or formAndMoveTo with a tile id.");
        }

        public static Refusal NoColonists()
        {
            return new Refusal(
                RefusalCode.NotNow,
                "There are no standing colonists on the map to form a caravan.",
                "Downed colonists cannot leave; rescue or revive first.");
        }

        public static Refusal UnknownDestination(int tile)
        {
            return new Refusal(
                RefusalCode.NotInList,
                "No tile " + tile + " on this planet.",
                "Call world_tile for tile ids.");
        }

        public static Json StatusReply(CaravanSeen caravan)
        {
            return Json.Object(
                ("id", Json.Number(caravan.Id)),
                ("tile", Json.Number(caravan.Tile)),
                ("destinationTile", Json.Text(caravan.HasDestination ? caravan.DestinationTile.ToString() : null)),
                ("paused", Json.Bool(caravan.Paused)),
                ("pawns", Json.TextList(caravan.Pawns)),
                ("foodDays", Json.Number(System.Math.Round(caravan.FoodDays, 2))),
                ("message", Json.Text("Caravan on tile " + caravan.Tile + (caravan.HasDestination ? ", walking to tile " + caravan.DestinationTile : ", holding.") + " Food " + System.Math.Round(caravan.FoodDays, 2) + " days.")));
        }

        public static Json FormedReply(CaravanSeen caravan, bool moved, int? destinationTile)
        {
            string where = moved ? "formed and walking to tile " + destinationTile
                : "formed on tile " + caravan.Tile;
            return Json.Object(
                ("changed", Json.Bool(true)),
                ("id", Json.Number(caravan.Id)),
                ("tile", Json.Number(caravan.Tile)),
                ("destinationTile", Json.Text(destinationTile?.ToString())),
                ("pawns", Json.TextList(caravan.Pawns)),
                ("message", Json.Text("Caravan " + where + ". The map view is closed; world_tile picks the next stop.")));
        }

        public static Json MoveReply(CaravanSeen caravan, int destinationTile)
        {
            return Json.Object(
                ("changed", Json.Bool(true)),
                ("tile", Json.Number(caravan.Tile)),
                ("destinationTile", Json.Number(destinationTile)),
                ("message", Json.Text("Caravan walking to tile " + destinationTile + ".")));
        }

        public static Json EnterReply(CaravanSeen caravan)
        {
            return Json.Object(
                ("changed", Json.Bool(true)),
                ("tile", Json.Number(caravan.Tile)),
                ("pawns", Json.TextList(caravan.Pawns)),
                ("message", Json.Text("Caravan entered tile " + caravan.Tile + "; the new map is loading.")));
        }
    }
}
