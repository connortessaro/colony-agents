using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;

namespace ColonyAgents.Core
{
    public static class ActionText
    {
        private const string KnownVerbs = "goto, haul, eat, rest, flee, hunt, designate, note, draft, undraft, attack, take_shelter";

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
                case "note": return ParseNote(rest, out action, out error);
                case "eat": return ParseNothingAfter(verb, rest, new Eat(), out action, out error);
                case "rest": return ParseNothingAfter(verb, rest, new Rest(), out action, out error);
                case "flee": return ParseNothingAfter(verb, rest, new Flee(), out action, out error);
                case "draft": return ParseNothingAfter(verb, rest, new Draft(), out action, out error);
                case "undraft": return ParseNothingAfter(verb, rest, new Undraft(), out action, out error);
                case "attack": return ParseAttack(rest, out action, out error);
                case "take_shelter": return ParseNothingAfter(verb, rest, new TakeShelter(), out action, out error);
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
                case WritePlanNote: return "note";
                case Eat: return "eat";
                case Rest: return "rest";
                case Flee: return "flee";
                case KeepGoing: return "keep going";
                case Draft: return "draft";
                case Undraft: return "undraft";
                case Attack attack: return "attack " + attack.Label;
                case TakeShelter: return "take_shelter";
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

        private static bool ParseNote(string[] rest, out ColonistAction? action, out string error)
        {
            action = null;
            error = "note needs text: note <text>";
            if (rest.Length == 0)
                return false;
            action = new WritePlanNote(string.Join(" ", rest));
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
