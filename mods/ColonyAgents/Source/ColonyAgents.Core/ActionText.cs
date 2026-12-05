using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace ColonyAgents.Core
{
    public static class ActionText
    {
        public const string DonePrefix = "Done: ";
        public const string RefusedPrefix = "Refused: ";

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
            ToolDefinition? tool = ToolSets.Pawn.Find(verb) ?? ToolSets.Overseer.Find(verb);
            if (tool == null)
            {
                error = "unknown action \"" + verb + "\". Known: " + string.Join(", ", ToolSets.Pawn.Names.Concat(ToolSets.Overseer.Names));
                return false;
            }
            string[] rest = words[1..];
            LineReading reading = tool.ReadLine != null ? tool.ReadLine(rest) : ReadInOrder(tool, rest);
            if (reading is LineNotRead notRead)
            {
                error = notRead.Error;
                return false;
            }
            MakeResult result = tool.Make(new TextToolArguments(((WordsByName)reading).Values));
            if (result is WrongArguments)
            {
                error = HelpFor(tool);
                return false;
            }
            action = ((Made)result).Action;
            return true;
        }

        private static string HelpFor(ToolDefinition tool)
        {
            if (tool.TextHelp.Length > 0)
                return tool.TextHelp;
            if (tool.Parameters.Length == 0)
                return tool.Name + " takes nothing after it";
            return tool.Name + " needs " + string.Join(" ", tool.Parameters.Select(parameter => "<" + parameter.Name + ">"));
        }

        public static string FormatResult(ActionResult result)
        {
            switch (result)
            {
                case Done done: return DonePrefix + done.Description;
                case Refused refused: return RefusedPrefix + refused.Reason;
                default: return result.ToString();
            }
        }

        public static ActionResult ParseResult(string text)
        {
            if (text.StartsWith(RefusedPrefix, StringComparison.Ordinal))
                return new Refused(text.Substring(RefusedPrefix.Length));
            if (text.StartsWith(DonePrefix, StringComparison.Ordinal))
                return new Done(text.Substring(DonePrefix.Length));
            return new Done(text);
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

        private static LineReading ReadInOrder(ToolDefinition tool, string[] words)
        {
            ToolParameter[] parameters = tool.Parameters;
            var values = new Dictionary<string, string>();
            if (parameters.Length == 0)
                return words.Length == 0 ? new WordsByName(values) : new LineNotRead(HelpFor(tool));
            bool lastTakesTheRest = parameters[^1].Type == "string";
            if (words.Length < parameters.Length || (!lastTakesTheRest && words.Length != parameters.Length))
                return new LineNotRead(HelpFor(tool));
            for (int index = 0; index < parameters.Length - 1; index++)
                values[parameters[index].Name] = words[index];
            values[parameters[^1].Name] = string.Join(" ", words[(parameters.Length - 1)..]);
            return new WordsByName(values);
        }
    }
}
