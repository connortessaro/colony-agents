using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record PowerNetReading(int X, int Z, int Generators, int ProducedWatts, int NeededWatts, int Batteries, int StoredWattDays, int CapacityWattDays, int Users);

    public sealed record UnpoweredBuilding(string Label, int X, int Z);

    public static class PowerText
    {
        public const int MostNetsShown = 3;
        public const int MostUnpoweredShown = 8;

        public static string Section(IReadOnlyList<PowerNetReading> nets, IReadOnlyList<UnpoweredBuilding> unpowered)
        {
            var lines = new List<string>();
            if (!nets.Any(net => net.Generators > 0))
                lines.Add(nets.Count == 0 && unpowered.Count == 0 ? "no generator is built, and nothing uses power" : "no generator is built");
            List<PowerNetReading> biggestFirst = nets.OrderByDescending(net => net.ProducedWatts).ThenByDescending(net => net.Users).ToList();
            lines.AddRange(biggestFirst.Take(MostNetsShown).Select(NetText));
            if (nets.Count > MostNetsShown)
                lines.Add("and " + (nets.Count - MostNetsShown) + " more nets");
            if (unpowered.Count > 0)
            {
                string shown = string.Join(", ", unpowered.Take(MostUnpoweredShown).Select(building => building.Label + " (" + building.X + "," + building.Z + ")"));
                string more = unpowered.Count > MostUnpoweredShown ? " and " + (unpowered.Count - MostUnpoweredShown) + " more" : "";
                lines.Add("on no net, so without power: " + shown + more);
            }
            return "Power:\n  " + string.Join("\n  ", lines);
        }

        private static string NetText(PowerNetReading net)
        {
            string made = net.Generators == 0
                ? "no generator"
                : Count(net.Generators, "generator makes", "generators make") + " " + net.ProducedWatts + " W";
            string text = "net at (" + net.X + "," + net.Z + "): " + made + ", " + Count(net.Users, "user needs", "users need") + " " + net.NeededWatts + " W";
            if (net.Batteries > 0)
                text += ", " + Count(net.Batteries, "battery holds", "batteries hold") + " " + net.StoredWattDays + " of " + net.CapacityWattDays + " Wd";
            return text;
        }

        private static string Count(int count, string one, string many)
        {
            return count + " " + (count == 1 ? one : many);
        }
    }
}
