using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record RoomTemperature(string Role, int CellX, int CellZ, double Celsius, int CellCount, bool FullyRoofed)
    {
        public IReadOnlyList<string> Climate { get; init; } = Array.Empty<string>();
    }

    public sealed record TemperatureFacts(IReadOnlyList<RoomTemperature> Rooms, double ComfortMinCelsius, double ComfortMaxCelsius);

    public static class TemperatureText
    {
        public const int MostRoomsShown = 8;
        public const double FreezingCelsius = 0;
        public const double SlowRotCelsius = 10;

        public static string Section(TemperatureFacts facts)
        {
            var text = new StringBuilder();
            text.Append("Room temperatures (colonists are comfortable from ").Append(Whole(facts.ComfortMinCelsius)).Append(" to ").Append(Whole(facts.ComfortMaxCelsius))
                .Append(" C; food stays frozen below 0 C and rots slowly below 10 C):");
            if (facts.Rooms.Count == 0)
                return text.Append(" no enclosed room yet").ToString();
            List<RoomTemperature> shown = facts.Rooms
                .OrderByDescending(room => room.Role.Length > 0)
                .ThenByDescending(room => room.CellCount)
                .Take(MostRoomsShown)
                .ToList();
            foreach (RoomTemperature room in shown)
                text.Append("\n  ").Append(RoomLine(room, facts));
            int more = facts.Rooms.Count - shown.Count;
            if (more > 0)
                text.Append("\n  and ").Append(more).Append(more == 1 ? " more room" : " more rooms");
            return text.ToString();
        }

        private static string RoomLine(RoomTemperature room, TemperatureFacts facts)
        {
            string line = (room.Role.Length > 0 ? room.Role : "room") + " at (" + room.CellX + "," + room.CellZ + "), " + room.CellCount + " cells, "
                + Whole(room.Celsius) + " C, " + (room.FullyRoofed ? "roofed" : "roof unfinished (outdoor temperature)") + ", "
                + (room.Climate.Count == 0 ? "no heater or cooler" : string.Join(", ", room.Climate.GroupBy(label => label).Select(CountedLabel)));
            string? comfort = Comfort(room.Celsius, facts);
            return line + ": " + (comfort == null ? "" : comfort + "; ") + Food(room.Celsius);
        }

        private static string CountedLabel(IGrouping<string, string> sameLabels)
        {
            int count = sameLabels.Count();
            return count == 1 ? sameLabels.Key : sameLabels.Key + " x" + count;
        }

        private static string? Comfort(double celsius, TemperatureFacts facts)
        {
            if (celsius < facts.ComfortMinCelsius)
                return "too cold for colonists";
            if (celsius > facts.ComfortMaxCelsius)
                return "too hot for colonists";
            return null;
        }

        private static string Food(double celsius)
        {
            if (celsius < FreezingCelsius)
                return "food stays frozen";
            if (celsius < SlowRotCelsius)
                return "food rots slowly";
            return "food rots";
        }

        private static int Whole(double celsius)
        {
            return (int)Math.Round(celsius, MidpointRounding.AwayFromZero);
        }
    }
}
