using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace ColonyAgents.Core
{
    public abstract class ToolArguments
    {
        public abstract bool Has(string name);

        public abstract bool TryText(string name, out string text);

        public abstract bool TryInt(string name, out int number);

        public abstract bool IsTrue(string name);

        protected static bool TryReadInt(string? word, out int number)
        {
            return int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
        }
    }

    public sealed class JsonToolArguments : ToolArguments
    {
        private readonly JsonElement arguments;

        public JsonToolArguments(JsonElement arguments)
        {
            this.arguments = arguments;
        }

        public override bool Has(string name)
        {
            return arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty(name, out _);
        }

        public override bool TryText(string name, out string text)
        {
            text = "";
            if (arguments.ValueKind != JsonValueKind.Object || !arguments.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String)
                return false;
            text = (value.GetString() ?? "").Trim();
            return text.Length > 0;
        }

        public override bool TryInt(string name, out int number)
        {
            number = 0;
            if (arguments.ValueKind != JsonValueKind.Object || !arguments.TryGetProperty(name, out JsonElement value))
                return false;
            if (value.ValueKind == JsonValueKind.Number)
                return value.TryGetInt32(out number);
            return value.ValueKind == JsonValueKind.String && TryReadInt(value.GetString(), out number);
        }

        public override bool IsTrue(string name)
        {
            if (arguments.ValueKind != JsonValueKind.Object || !arguments.TryGetProperty(name, out JsonElement value))
                return false;
            return value.ValueKind == JsonValueKind.True || (value.ValueKind == JsonValueKind.String && value.GetString()?.Trim().ToLowerInvariant() == "true");
        }
    }

    public sealed class TextToolArguments : ToolArguments
    {
        private readonly IReadOnlyDictionary<string, string> words;

        public TextToolArguments(IReadOnlyDictionary<string, string> words)
        {
            this.words = words;
        }

        public override bool Has(string name)
        {
            return words.ContainsKey(name);
        }

        public override bool TryText(string name, out string text)
        {
            text = words.TryGetValue(name, out string? word) ? word.Trim() : "";
            return text.Length > 0;
        }

        public override bool TryInt(string name, out int number)
        {
            number = 0;
            return words.TryGetValue(name, out string? word) && TryReadInt(word, out number);
        }

        public override bool IsTrue(string name)
        {
            return words.TryGetValue(name, out string? word) && word.Trim().ToLowerInvariant() == "true";
        }
    }
}
