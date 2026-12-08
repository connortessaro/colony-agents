using System;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace ColonyAgents.Core
{
    public static class ToolCallAction
    {
        public static bool TryMake(ToolCall call, ToolSet offered, [NotNullWhen(true)] out ColonistAction? action, out string error)
        {
            action = null;
            error = "";
            ToolDefinition? tool = offered.Find(call.Name);
            if (tool == null)
            {
                error = "unknown tool \"" + call.Name + "\". Known: " + string.Join(", ", offered.Names);
                return false;
            }
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(call.ArgumentsJson.Trim().Length == 0 ? "{}" : call.ArgumentsJson);
            }
            catch (JsonException)
            {
                error = call.Name + " arguments are not JSON";
                return false;
            }
            using (document)
            {
                MakeResult result;
                try
                {
                    result = tool.Make(new JsonToolArguments(document.RootElement));
                }
                catch (InvalidOperationException)
                {
                    error = call.Name + " arguments hold text that is not valid";
                    return false;
                }
                if (result is WrongArguments wrong)
                {
                    error = call.Name + " " + wrong.Need;
                    return false;
                }
                action = ((Made)result).Action;
                return true;
            }
        }

        public static Riders ReadRiders(ToolCall call)
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(call.ArgumentsJson.Trim().Length == 0 ? "{}" : call.ArgumentsJson);
            }
            catch (JsonException)
            {
                return new Riders("", "", "");
            }
            using (document)
            {
                var arguments = new JsonToolArguments(document.RootElement);
                return new Riders(
                    RecentThoughts.Cut(RiderText(arguments, "thought")),
                    PlanNote.Cut(RiderText(arguments, "plan")),
                    IdentityText.Cut(RiderText(arguments, "about_me")));
            }
        }

        private static string RiderText(ToolArguments arguments, string name)
        {
            try
            {
                return arguments.TryText(name, out string text) ? text : "";
            }
            catch (InvalidOperationException)
            {
                return "";
            }
        }
    }
}
