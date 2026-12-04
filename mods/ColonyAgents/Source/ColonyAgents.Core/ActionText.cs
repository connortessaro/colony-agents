using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;

namespace ColonyAgents.Core
{
    public static class ActionText
    {
        public static bool TryParse(string line, [NotNullWhen(true)] out ColonistAction? action, out string error)
        {
            action = null;
            error = "";
            string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                error = "the action is empty";
                return false;
            }
            string verb = words[0].ToLowerInvariant();
            string[] rest = words.Skip(1).ToArray();
            switch (verb)
            {
                case "eat": return ParseNothingAfter(verb, rest, new Eat(), out action, out error);
                case "rest": return ParseNothingAfter(verb, rest, new Rest(), out action, out error);
                case "flee": return ParseNothingAfter(verb, rest, new Flee(), out action, out error);
                case "take_shelter": return ParseNothingAfter(verb, rest, new TakeShelter(), out action, out error);
                case "attack": return ParseAttack(rest, out action, out error);
                case "undraft": return ParseNothingAfter(verb, rest, new Undraft(), out action, out error);
                case "say": return ParseSay(rest, out action, out error);
                case "equip": return ParseLabel(verb, rest, label => new Equip(label), out action, out error);
                case "wear": return ParseLabel(verb, rest, label => new Wear(label), out action, out error);
                case "keep_going": return ParseNothingAfter(verb, rest, new KeepGoing(), out action, out error);
                case "zone": return ParseZone(rest, out action, out error);
                case "start_farm": return ParseNothingAfter(verb, rest, new StartFarm(), out action, out error);
                case "build": return ParseBuild(rest, out action, out error);
                case "build_room": return ParseBuildRoom(rest, out action, out error);
                case "designate": return ParseDesignate(rest, out action, out error);
                case "bill": return ParseBill(rest, out action, out error);
                case "set_work": return ParseSetWork(rest, out action, out error);
                case "defend": return ParseDefend(rest, out action, out error);
                case "stand_down": return ParseNothingAfter(verb, rest, new StandDown(), out action, out error);
                case "arm": return ParseArm(rest, out action, out error);
                case "wait": return ParseNothingAfter(verb, rest, new Wait(), out action, out error);
                default:
                    error = "unknown action \"" + verb + "\". Known: " + string.Join(", ", ActionTools.Names().Concat(ActionTools.OverseerNames()));
                    return false;
            }
        }

        public static string FormatResult(ActionResult result)
        {
            switch (result)
            {
                case Done done: return "Done: " + done.Description;
                case Refused refused: return "Refused: " + refused.Reason;
                default: return result.ToString();
            }
        }

        public static string FormatRiders(Riders riders)
        {
            var shown = new List<string>();
            if (riders.Thought.Length > 0)
                shown.Add("thought: " + riders.Thought);
            if (riders.Plan.Length > 0)
                shown.Add("plan: " + riders.Plan);
            if (riders.AboutMe.Length > 0)
                shown.Add("about me: " + riders.AboutMe);
            return string.Join(" | ", shown);
        }

        private static bool ParseDesignate(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "designate needs work and two numbers: designate <chop|harvest|mine> <x> <z>, or designate hunt <label> <x> <z>";
            if (rest.Length < 3 || !MarkRules.TryReadWork(rest[0], out WorkToMark work) || !TryNumber(rest[^2], out int x) || !TryNumber(rest[^1], out int z))
                return false;
            string label = string.Join(" ", rest[1..^2]);
            if (work != WorkToMark.Hunt && label.Length > 0)
                return false;
            if (work == WorkToMark.Hunt && label.Length == 0)
            {
                error = "designate hunt needs the animal's label: designate hunt <label> <x> <z>";
                return false;
            }
            action = new Designate(work, x, z, label);
            error = "";
            return true;
        }

        private static bool ParseBuild(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "build needs what and two numbers: build <campfire|crafting_spot|sleeping_spot|butcher_spot|wall|door> <x> <z>";
            if (rest.Length != 3 || !BuildRules.TryReadKind(rest[0], out BuildingKind what) || !TryNumber(rest[1], out int x) || !TryNumber(rest[2], out int z))
                return false;
            action = new PlaceBuilding(what, x, z);
            error = "";
            return true;
        }

        private static bool ParseBuildRoom(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "build_room needs four numbers: build_room <x> <z> <width> <depth>";
            if (rest.Length != 4 || !TryNumber(rest[0], out int x) || !TryNumber(rest[1], out int z) || !TryNumber(rest[2], out int width) || !TryNumber(rest[3], out int depth))
                return false;
            action = new PlaceRoom(x, z, width, depth);
            error = "";
            return true;
        }

        private static bool ParseAttack(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "attack needs a creature label: attack <label>";
            if (rest.Length == 0)
                return false;
            action = new Attack(string.Join(" ", rest));
            error = "";
            return true;
        }

        private static bool ParseSay(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "say needs a colonist name and words: say <name> <text>";
            if (rest.Length < 2)
                return false;
            action = new Say(rest[0], string.Join(" ", rest[1..]));
            error = "";
            return true;
        }

        private static bool ParseLabel(string verb, string[] rest, Func<string, ColonistAction> make, out ColonistAction? action, out string error)
        {
            action = null;
            error = verb + " needs an item label: " + verb + " <label>";
            if (rest.Length == 0)
                return false;
            action = make(string.Join(" ", rest));
            error = "";
            return true;
        }

        private static bool ParseZone(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "zone needs a kind and four numbers: zone <stockpile|growing> <x> <z> <x2> <z2>";
            if (rest.Length != 5 || !ZoneRules.TryReadKind(rest[0], out ZoneKind kind)
                || !TryNumber(rest[1], out int x) || !TryNumber(rest[2], out int z) || !TryNumber(rest[3], out int x2) || !TryNumber(rest[4], out int z2))
                return false;
            action = new PlaceZone(kind, x, z, x2, z2);
            error = "";
            return true;
        }

        private static bool ParseBill(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "bill needs a recipe and a bench: bill <recipe> at <bench> [keep <count>]";
            bool keepGiven = rest.Length >= 2 && rest[^2].Equals("keep", StringComparison.OrdinalIgnoreCase);
            int keep = 0;
            if (keepGiven)
            {
                if (!TryNumber(rest[^1], out keep) || keep < 0)
                    return false;
                rest = rest[..^2];
            }
            int at = Array.FindLastIndex(rest, word => word.Equals("at", StringComparison.OrdinalIgnoreCase));
            if (at <= 0 || at == rest.Length - 1)
                return false;
            string recipe = string.Join(" ", rest[..at]);
            string bench = string.Join(" ", rest[(at + 1)..]);
            action = keepGiven && keep == 0 ? new StopBill(recipe, bench) : new QueueBill(recipe, bench, keep);
            error = "";
            return true;
        }

        private static bool ParseSetWork(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "set_work needs a colonist, a work type and a priority from 0 to " + WorkRules.LowestPriority + ": set_work <colonist> <type> <priority>";
            if (rest.Length < 3 || !TryNumber(rest[^1], out int priority) || !WorkRules.IsPriority(priority))
                return false;
            action = new SetColonistWork(rest[0], string.Join(" ", rest[1..^1]), priority);
            error = "";
            return true;
        }

        private static bool ParseDefend(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "defend needs two numbers: defend <x> <z>";
            if (rest.Length != 2 || !TryNumber(rest[0], out int x) || !TryNumber(rest[1], out int z))
                return false;
            action = new DefendCell(x, z);
            error = "";
            return true;
        }

        private static bool ParseArm(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "arm needs a colonist and a weapon label: arm <colonist> <weapon>";
            if (rest.Length < 2)
                return false;
            action = new ArmColonist(rest[0], string.Join(" ", rest[1..]));
            error = "";
            return true;
        }

        private static bool ParseNothingAfter(string verb, string[] rest, ColonistAction result, out ColonistAction? action, out string error)
        {
            action = null;
            error = verb + " takes nothing after it";
            if (rest.Length != 0)
                return false;
            action = result;
            error = "";
            return true;
        }

        private static bool TryNumber(string word, out int number)
        {
            return int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
        }
    }
}
