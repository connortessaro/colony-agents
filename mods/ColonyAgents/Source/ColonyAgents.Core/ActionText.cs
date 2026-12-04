using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;

namespace ColonyAgents.Core
{
    public static class ActionText
    {
        private const string KnownVerbs = "goto, haul, eat, rest, flee, hunt, designate, build, zone, bill, work, draft, undraft, attack, take_shelter, say, equip, wear, look_soil, start_farm";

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
                case "goto": return ParseGoTo(rest, out action, out error);
                case "haul": return ParseHaul(rest, out action, out error);
                case "hunt": return ParseHunt(rest, out action, out error);
                case "designate": return ParseDesignate(rest, out action, out error);
                case "build": return ParseBuild(rest, out action, out error);
                case "zone": return ParseZone(rest, out action, out error);
                case "bill": return ParseBill(rest, out action, out error);
                case "work": return ParseWork(rest, out action, out error);
                case "eat": return ParseNothingAfter(verb, rest, new Eat(), out action, out error);
                case "rest": return ParseNothingAfter(verb, rest, new Rest(), out action, out error);
                case "flee": return ParseNothingAfter(verb, rest, new Flee(), out action, out error);
                case "draft": return ParseNothingAfter(verb, rest, new Draft(), out action, out error);
                case "undraft": return ParseNothingAfter(verb, rest, new Undraft(), out action, out error);
                case "attack": return ParseAttack(rest, out action, out error);
                case "take_shelter": return ParseNothingAfter(verb, rest, new TakeShelter(), out action, out error);
                case "say": return ParseSay(rest, out action, out error);
                case "equip": return ParseLabel(verb, rest, label => new Equip(label), out action, out error);
                case "wear": return ParseLabel(verb, rest, label => new Wear(label), out action, out error);
                case "look_soil": return ParseNothingAfter(verb, rest, new LookSoil(), out action, out error);
                case "start_farm": return ParseNothingAfter(verb, rest, new StartFarm(), out action, out error);
                default:
                    error = "unknown action \"" + verb + "\". Known: " + KnownVerbs;
                    return false;
            }
        }

        public static string Format(ColonistAction action)
        {
            switch (action)
            {
                case GoTo goTo: return "goto " + goTo.CellX + " " + goTo.CellZ;
                case Haul haul: return "haul " + haul.Label + " " + haul.CellX + " " + haul.CellZ;
                case Hunt hunt: return "hunt " + hunt.Label;
                case Designate designate: return "designate " + MarkRules.Word(designate.Work) + " " + designate.CellX + " " + designate.CellZ;
                case PlaceBuilding building: return "build " + BuildRules.Word(building.What) + " " + building.CellX + " " + building.CellZ;
                case PlaceZone zone: return "zone " + ZoneRules.Word(zone.Kind) + " " + zone.FromX + " " + zone.FromZ + " " + zone.ToX + " " + zone.ToZ;
                case QueueBill bill: return "bill " + bill.Recipe + " at " + bill.Bench;
                case SetWorkPriority work: return "work " + work.WorkType + " " + work.Priority;
                case Eat: return "eat";
                case Rest: return "rest";
                case Flee: return "flee";
                case KeepGoing: return "keep going";
                case Draft: return "draft";
                case Undraft: return "undraft";
                case Attack attack: return "attack " + attack.Label;
                case TakeShelter: return "take_shelter";
                case Say say: return "say " + say.To + " " + say.Text;
                case Equip equip: return "equip " + equip.Label;
                case Wear wear: return "wear " + wear.Label;
                case LookSoil: return "look_soil";
                case StartFarm: return "start_farm";
                case SetColonistWork setWork: return "set_work " + setWork.Colonist + " " + setWork.WorkType + " " + setWork.Priority;
                case Wait: return "wait";
                default: return action.ToString();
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

        private static bool ParseGoTo(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "goto needs two numbers: goto <x> <z>";
            if (rest.Length != 2 || !TryNumber(rest[0], out int x) || !TryNumber(rest[1], out int z))
                return false;
            action = new GoTo(x, z);
            error = "";
            return true;
        }

        private static bool ParseHaul(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "haul needs a label and two numbers: haul <label> <x> <z>";
            if (rest.Length < 3 || !TryNumber(rest[^2], out int x) || !TryNumber(rest[^1], out int z))
                return false;
            action = new Haul(string.Join(" ", rest[..^2]), x, z);
            error = "";
            return true;
        }

        private static bool ParseHunt(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "hunt needs an animal label: hunt <label>";
            if (rest.Length == 0)
                return false;
            action = new Hunt(string.Join(" ", rest));
            error = "";
            return true;
        }

        private static bool ParseDesignate(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "designate needs work and two numbers: designate <chop|harvest|hunt|mine> <x> <z>";
            if (rest.Length != 3 || !MarkRules.TryReadWork(rest[0], out WorkToMark work) || !TryNumber(rest[1], out int x) || !TryNumber(rest[2], out int z))
                return false;
            action = new Designate(work, x, z);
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
            error = "bill needs a recipe and a bench: bill <recipe> at <bench>";
            int at = Array.FindLastIndex(rest, word => word.Equals("at", StringComparison.OrdinalIgnoreCase));
            if (at <= 0 || at == rest.Length - 1)
                return false;
            action = new QueueBill(string.Join(" ", rest[..at]), string.Join(" ", rest[(at + 1)..]));
            error = "";
            return true;
        }

        private static bool ParseWork(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "work needs a work type and a priority from 0 to " + WorkRules.LowestPriority + ": work <type> <priority>";
            if (rest.Length < 2 || !TryNumber(rest[^1], out int priority) || !WorkRules.IsPriority(priority))
                return false;
            action = new SetWorkPriority(string.Join(" ", rest[..^1]), priority);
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
