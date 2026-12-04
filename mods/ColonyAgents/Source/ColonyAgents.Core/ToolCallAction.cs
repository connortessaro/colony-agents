using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;

namespace ColonyAgents.Core
{
    public static class ToolCallAction
    {
        public static bool TryMake(ToolCall call, [NotNullWhen(true)] out ColonistAction? action, out string error)
        {
            action = null;
            error = "";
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
                JsonElement arguments = document.RootElement;
                switch (call.Name)
                {
                    case "goto":
                        if (!TryInt(arguments, "x", out int gx) || !TryInt(arguments, "z", out int gz))
                            return Fail(call.Name, "needs integer x and z", out error);
                        action = new GoTo(gx, gz);
                        return true;
                    case "haul":
                        if (!TryText(arguments, "label", out string haulLabel) || !TryInt(arguments, "x", out int hx) || !TryInt(arguments, "z", out int hz))
                            return Fail(call.Name, "needs a label and integer x and z", out error);
                        action = new Haul(haulLabel, hx, hz);
                        return true;
                    case "hunt":
                        if (!TryText(arguments, "label", out string huntLabel))
                            return Fail(call.Name, "needs a label", out error);
                        action = new Hunt(huntLabel);
                        return true;
                    case "designate":
                        if (!TryText(arguments, "work", out string workWord) || !MarkRules.TryReadWork(workWord, out WorkToMark work) || !TryInt(arguments, "x", out int dx) || !TryInt(arguments, "z", out int dz))
                            return Fail(call.Name, "needs work (chop, harvest, hunt or mine) and integer x and z", out error);
                        action = new Designate(work, dx, dz);
                        return true;
                    case "note":
                        if (!TryText(arguments, "text", out string noteText))
                            return Fail(call.Name, "needs text", out error);
                        action = new WritePlanNote(noteText);
                        return true;
                    case "eat": action = new Eat(); return true;
                    case "rest": action = new Rest(); return true;
                    case "flee": action = new Flee(); return true;
                    case "keep_going": action = new KeepGoing(); return true;
                    case "draft": action = new Draft(); return true;
                    case "undraft": action = new Undraft(); return true;
                    case "attack":
                        if (!TryText(arguments, "label", out string attackLabel))
                            return Fail(call.Name, "needs a label", out error);
                        action = new Attack(attackLabel);
                        return true;
                    case "take_shelter": action = new TakeShelter(); return true;
                    default:
                        error = "unknown tool \"" + call.Name + "\". Known: " + ActionTools.KnownNames;
                        return false;
                }
            }
        }

        private static bool Fail(string name, string need, out string error)
        {
            error = name + " " + need;
            return false;
        }

        private static bool TryInt(JsonElement arguments, string name, out int number)
        {
            number = 0;
            if (arguments.ValueKind != JsonValueKind.Object || !arguments.TryGetProperty(name, out JsonElement value))
                return false;
            if (value.ValueKind == JsonValueKind.Number)
                return value.TryGetInt32(out number);
            return value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
        }

        private static bool TryText(JsonElement arguments, string name, out string text)
        {
            text = "";
            if (arguments.ValueKind != JsonValueKind.Object || !arguments.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String)
                return false;
            text = (value.GetString() ?? "").Trim();
            return text.Length > 0;
        }
    }
}
