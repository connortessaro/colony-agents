using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record CellRectangle(int FromX, int FromZ, int ToX, int ToZ)
    {
        public static readonly ToolParameter[] Parameters =
        {
            CellParameters.X,
            CellParameters.Z,
            new ToolParameter("x2", "integer", "Corner x, for a rectangle from x,z to x2,z2", Required: false),
            new ToolParameter("z2", "integer", "Corner z, for a rectangle from x,z to x2,z2", Required: false),
        };

        public bool IsOneCell => FromX == ToX && FromZ == ToZ;

        public string Words => IsOneCell ? FromX + " " + FromZ : FromX + " " + FromZ + " " + ToX + " " + ToZ;

        public string Where => IsOneCell ? "at (" + FromX + "," + FromZ + ")" : "in the rectangle (" + FromX + "," + FromZ + ") to (" + ToX + "," + ToZ + ")";

        public static bool TryMake(ToolArguments arguments, out CellRectangle cells)
        {
            cells = new CellRectangle(0, 0, 0, 0);
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z))
                return false;
            if (!arguments.Has("x2") && !arguments.Has("z2"))
            {
                cells = new CellRectangle(x, z, x, z);
                return true;
            }
            if (!arguments.TryInt("x2", out int x2) || !arguments.TryInt("z2", out int z2))
                return false;
            cells = new CellRectangle(x, z, x2, z2);
            return true;
        }

        public static LineReading ReadLine(string[] words, string help)
        {
            if ((words.Length != 2 && words.Length != 4) || !words.All(IsNumber))
                return new LineNotRead(help);
            var values = new Dictionary<string, string> { ["x"] = words[0], ["z"] = words[1] };
            if (words.Length == 4)
            {
                values["x2"] = words[2];
                values["z2"] = words[3];
            }
            return new WordsByName(values);
        }

        private static bool IsNumber(string word)
        {
            return int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
        }
    }

    public enum DeconstructCheck { Allowed, NaturalRock, AlreadyMarked, GameRefuses }

    public sealed record StandingBuilding(string Label, int CellX, int CellZ, DeconstructCheck Check, string GameReason = "");

    public abstract record DeconstructPlan;

    public sealed record BuildingsToDeconstruct(IReadOnlyList<StandingBuilding> Buildings, string Done) : DeconstructPlan;

    public sealed record DeconstructRefused(string Reason) : DeconstructPlan;

    public sealed record PlannedBuilding(string Label, bool IsFrame);

    public static class DeconstructRules
    {
        public const int MostBuildingsAtOnce = 40;

        public static DeconstructPlan Plan(CellRectangle cells, IReadOnlyList<StandingBuilding> found)
        {
            List<StandingBuilding> allowed = found.Where(building => building.Check == DeconstructCheck.Allowed).ToList();
            if (cells.IsOneCell)
                allowed = allowed.Take(1).ToList();
            if (allowed.Count > MostBuildingsAtOnce)
                return new DeconstructRefused(cells.Where + " there are " + allowed.Count + " colony buildings, and I deconstruct at most " + MostBuildingsAtOnce + " at once; I use a smaller rectangle");
            if (allowed.Count == 0)
                return new DeconstructRefused(NothingToDeconstruct(cells, found));
            string done = "marked " + allowed.Count + (allowed.Count == 1 ? " building " : " buildings ") + cells.Where
                + " to deconstruct as Construction work: " + UndoRules.Counted(allowed.Select(building => building.Label))
                + "; colonists get back part of the materials, and unmark takes the order back";
            return new BuildingsToDeconstruct(allowed, done);
        }

        private static string NothingToDeconstruct(CellRectangle cells, IReadOnlyList<StandingBuilding> found)
        {
            if (found.Count == 0)
                return cells.IsOneCell
                    ? "there is no finished building " + cells.Where + "; cancel removes blueprints and frames"
                    : "there is no finished colony building " + cells.Where + "; cancel removes blueprints and frames";
            if (!cells.IsOneCell)
            {
                int marked = found.Count(building => building.Check == DeconstructCheck.AlreadyMarked);
                return "no colony building " + cells.Where + " can be marked to deconstruct" + (marked > 0 ? ": " + marked + " are already marked" : "");
            }
            StandingBuilding top = found[0];
            string what = "the " + top.Label + " " + cells.Where;
            switch (top.Check)
            {
                case DeconstructCheck.NaturalRock:
                    return what + " is natural rock, which cannot be deconstructed; designate mine digs it out";
                case DeconstructCheck.AlreadyMarked:
                    return what + " is already marked to deconstruct";
                default:
                    return "the game will not let the colony deconstruct " + what + (top.GameReason.Length > 0 ? ": " + top.GameReason.TrimEnd('.') : "");
            }
        }
    }

    public static class UndoRules
    {
        public static ActionResult Cancelled(CellRectangle cells, IReadOnlyList<PlannedBuilding> planned)
        {
            if (planned.Count == 0)
                return new Refused("there is no colony blueprint or frame " + cells.Where);
            int frames = planned.Count(building => building.IsFrame);
            int blueprints = planned.Count - frames;
            var kinds = new List<string>();
            if (blueprints > 0)
                kinds.Add(Amount(blueprints, "blueprint"));
            if (frames > 0)
                kinds.Add(Amount(frames, "frame"));
            return new Done("cancelled " + string.Join(" and ", kinds) + " " + cells.Where + ": "
                + Counted(planned.Select(building => building.Label)) + (frames > 0 ? "; materials already brought to a frame drop on the ground" : ""));
        }

        public static ActionResult Unmarked(CellRectangle cells, IReadOnlyList<string> designationNames)
        {
            if (designationNames.Count == 0)
                return new Refused("there is no mark " + cells.Where + " to remove");
            return new Done("removed " + Amount(designationNames.Count, "mark") + " " + cells.Where + ": " + Counted(designationNames.Select(MarkWord)));
        }

        public static string Counted(IEnumerable<string> labels)
        {
            return string.Join(", ", labels
                .GroupBy(label => label)
                .OrderByDescending(group => group.Count())
                .Select(group => group.Count() > 1 ? group.Key + " x" + group.Count() : group.Key));
        }

        private static string MarkWord(string designationName)
        {
            switch (designationName)
            {
                case "Mine":
                case "MineVein":
                    return "mine";
                case "HarvestPlant":
                    return "chop or harvest";
                case "CutPlant":
                    return "cut";
                default:
                    return designationName.ToLowerInvariant();
            }
        }

        private static string Amount(int count, string noun)
        {
            return count + " " + noun + (count == 1 ? "" : "s");
        }
    }
}
