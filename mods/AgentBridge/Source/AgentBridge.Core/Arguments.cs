using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AgentBridge.Core
{
    public abstract class Arg
    {
        protected Arg(string name, string description, bool required)
        {
            Name = name;
            Description = description;
            Required = required;
        }

        public string Name { get; }

        public string Description { get; }

        public bool Required { get; }

        public abstract Refusal? Check(Json value, string path);

        public abstract Json Schema();

        public static Arg Number(string name, string description, bool required = false, double min = double.MinValue, double max = double.MaxValue)
        {
            return new NumberArg(name, description, required, min, max);
        }

        public static Arg Text(string name, string description, bool required = false)
        {
            return new TextArg(name, description, required);
        }

        public static Arg Bool(string name, string description)
        {
            return new BoolArg(name, description);
        }

        public static Arg TextList(string name, string description)
        {
            return new StringListArg(name, description);
        }

        public static Arg Object(string name, string description, bool required = false)
        {
            return new ObjectArg(name, description, required);
        }

        public static Arg Choice(string name, string description, IReadOnlyList<string> choices, bool required = false)
        {
            return new ChoiceArg(name, description, choices, required);
        }

        public static Arg ChoiceList(string name, string description, IReadOnlyList<string> choices)
        {
            return new ChoiceListArg(name, description, choices);
        }

        public static Arg KindList(string name, string description, IReadOnlyList<ArgVariant> variants)
        {
            return new KindListArg(name, description, variants);
        }

        protected Json WithDescription(Json schema)
        {
            return schema.Set("description", Description);
        }

        protected static Refusal WrongType(string path, string wanted, Json value)
        {
            return new Refusal(
                RefusalCode.WrongType,
                "`" + path + "` must be " + wanted + ", not " + KindName(value) + ".",
                "Send `" + path + "` as " + wanted + ".");
        }

        private static string KindName(Json value)
        {
            switch (value.Kind)
            {
                case JsonKind.Null: return "null";
                case JsonKind.Bool: return "a true/false value";
                case JsonKind.Number: return "a number";
                case JsonKind.Text: return "a string";
                case JsonKind.List: return "a list";
                default: return "an object";
            }
        }
    }

    public sealed class ArgVariant
    {
        public ArgVariant(string kind, string description, IReadOnlyList<Arg> arguments)
        {
            Kind = kind;
            Description = description;
            Arguments = arguments;
        }

        public string Kind { get; }

        public string Description { get; }

        public IReadOnlyList<Arg> Arguments { get; }
    }

    public static class ArgumentChecker
    {
        public static Refusal? Check(string toolName, IReadOnlyList<Arg> specs, Json arguments, string pathPrefix = "")
        {
            if (arguments.Kind != JsonKind.Object)
            {
                return new Refusal(
                    RefusalCode.WrongType,
                    "The arguments of " + toolName + " must be an object.",
                    "Send the arguments as a JSON object, such as {}.");
            }
            foreach (KeyValuePair<string, Json> field in arguments.Fields)
            {
                if (specs.All(spec => spec.Name != field.Key))
                {
                    return UnknownArgument(toolName, specs, pathPrefix + field.Key);
                }
            }
            foreach (Arg spec in specs)
            {
                Json? value = arguments.Get(spec.Name);
                string path = pathPrefix + spec.Name;
                if (value == null)
                {
                    if (spec.Required)
                    {
                        return new Refusal(
                            RefusalCode.MissingArgument,
                            toolName + " needs `" + path + "`.",
                            "Add `" + path + "`: " + spec.Description);
                    }
                    continue;
                }
                Refusal? refusal = spec.Check(value, path);
                if (refusal != null)
                {
                    return refusal;
                }
            }
            return null;
        }

        public static Json ObjectSchema(IReadOnlyList<Arg> specs)
        {
            Json properties = Json.Object();
            foreach (Arg spec in specs)
            {
                properties.Set(spec.Name, spec.Schema());
            }
            Json schema = Json.Object(
                ("type", "object"),
                ("properties", properties),
                ("additionalProperties", false));
            string[] required = specs.Where(spec => spec.Required).Select(spec => spec.Name).ToArray();
            if (required.Length > 0)
            {
                schema.Set("required", Json.TextList(required));
            }
            return schema;
        }

        private static Refusal UnknownArgument(string toolName, IReadOnlyList<Arg> specs, string path)
        {
            string name = path.Substring(path.LastIndexOf('.') + 1);
            string? closest = Closest(name, specs.Select(spec => spec.Name));
            string known = specs.Count == 0
                ? toolName + " takes no arguments."
                : "Known arguments: " + string.Join(", ", specs.Select(spec => "`" + spec.Name + "`")) + ".";
            string hint = closest != null ? "Did you mean `" + closest + "`? " + known : known;
            return new Refusal(RefusalCode.UnknownArgument, toolName + " does not take `" + path + "`.", hint);
        }

        private static string? Closest(string name, IEnumerable<string> known)
        {
            string? best = null;
            int bestDistance = int.MaxValue;
            foreach (string candidate in known)
            {
                int distance = EditDistance(name.ToLowerInvariant(), candidate.ToLowerInvariant());
                if (distance < bestDistance)
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }
            return best != null && bestDistance <= Math.Max(2, name.Length / 3) ? best : null;
        }

        private static int EditDistance(string a, string b)
        {
            int[] previous = Enumerable.Range(0, b.Length + 1).ToArray();
            for (int i = 1; i <= a.Length; i++)
            {
                int[] current = new int[b.Length + 1];
                current[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int replace = previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                    current[j] = Math.Min(replace, Math.Min(previous[j] + 1, current[j - 1] + 1));
                }
                previous = current;
            }
            return previous[b.Length];
        }
    }

    internal sealed class NumberArg : Arg
    {
        private readonly double min;
        private readonly double max;

        public NumberArg(string name, string description, bool required, double min, double max) : base(name, description, required)
        {
            this.min = min;
            this.max = max;
        }

        public override Refusal? Check(Json value, string path)
        {
            if (value.Kind != JsonKind.Number)
            {
                return WrongType(path, "a number", value);
            }
            if (value.AsNumber < min || value.AsNumber > max)
            {
                return new Refusal(
                    RefusalCode.OutOfRange,
                    "`" + path + "` is " + Show(value.AsNumber) + ", outside " + Show(min) + " to " + Show(max) + ".",
                    "Send a number from " + Show(min) + " to " + Show(max) + ".");
            }
            return null;
        }

        public override Json Schema()
        {
            Json schema = Json.Object(("type", "number"));
            if (min > double.MinValue)
            {
                schema.Set("minimum", min);
            }
            if (max < double.MaxValue)
            {
                schema.Set("maximum", max);
            }
            return WithDescription(schema);
        }

        private static string Show(double number) => number.ToString("0.##", CultureInfo.InvariantCulture);
    }

    internal sealed class TextArg : Arg
    {
        public TextArg(string name, string description, bool required) : base(name, description, required)
        {
        }

        public override Refusal? Check(Json value, string path)
        {
            if (value.Kind != JsonKind.Text || value.AsText.Length == 0)
            {
                return WrongType(path, "a non-empty string", value);
            }
            return null;
        }

        public override Json Schema() => WithDescription(Json.Object(("type", "string"), ("minLength", 1)));
    }

    internal sealed class BoolArg : Arg
    {
        public BoolArg(string name, string description) : base(name, description, false)
        {
        }

        public override Refusal? Check(Json value, string path)
        {
            if (value.Kind != JsonKind.Bool)
            {
                return WrongType(path, "a true/false value", value);
            }
            return null;
        }

        public override Json Schema() => WithDescription(Json.Object(("type", "boolean")));
    }

    internal sealed class StringListArg : Arg
    {
        public StringListArg(string name, string description) : base(name, description, false)
        {
        }

        public override Refusal? Check(Json value, string path)
        {
            if (value.Kind != JsonKind.List)
            {
                return WrongType(path, "a list of strings", value);
            }
            foreach (Json item in value.Items)
            {
                if (item.Kind != JsonKind.Text)
                {
                    return WrongType(path + "[]", "strings", item);
                }
            }
            return null;
        }

        public override Json Schema() => WithDescription(Json.Object(("type", "array"), ("items", Json.Object(("type", "string")))));
    }

    internal sealed class ObjectArg : Arg
    {
        public ObjectArg(string name, string description, bool required) : base(name, description, required)
        {
        }

        public override Refusal? Check(Json value, string path)
        {
            if (value.Kind != JsonKind.Object)
            {
                return WrongType(path, "an object", value);
            }
            foreach (KeyValuePair<string, Json> pair in value.Fields)
            {
                if (pair.Value.Kind != JsonKind.Number)
                {
                    return WrongType(path + "." + pair.Key, "a number", pair.Value);
                }
            }
            return null;
        }

        public override Json Schema() => WithDescription(Json.Object(("type", "object"), ("additionalProperties", Json.Object(("type", "number")))));
    }

    internal sealed class ChoiceArg : Arg
    {
        private readonly IReadOnlyList<string> choices;

        public ChoiceArg(string name, string description, IReadOnlyList<string> choices, bool required) : base(name, description, required)
        {
            this.choices = choices;
        }

        public override Refusal? Check(Json value, string path)
        {
            if (value.Kind != JsonKind.Text)
            {
                return WrongType(path, "a string", value);
            }
            return ChoiceListArg.CheckChoice(value.AsText, path, choices);
        }

        public override Json Schema()
        {
            return WithDescription(Json.Object(("type", "string"), ("enum", Json.TextList(choices))));
        }
    }

    internal sealed class ChoiceListArg : Arg
    {
        private readonly IReadOnlyList<string> choices;

        public ChoiceListArg(string name, string description, IReadOnlyList<string> choices) : base(name, description, false)
        {
            this.choices = choices;
        }

        public static Refusal? CheckChoice(string chosen, string path, IReadOnlyList<string> choices)
        {
            if (choices.Contains(chosen))
            {
                return null;
            }
            return new Refusal(
                RefusalCode.NotInList,
                "`" + path + "` is \"" + chosen + "\", which is not a choice.",
                "Pick one of: " + string.Join(", ", choices) + ".");
        }

        public override Refusal? Check(Json value, string path)
        {
            if (value.Kind != JsonKind.List)
            {
                return WrongType(path, "a list of strings", value);
            }
            for (int i = 0; i < value.Items.Count; i++)
            {
                Json item = value.Items[i];
                string itemPath = path + "[" + i + "]";
                if (item.Kind != JsonKind.Text)
                {
                    return WrongType(itemPath, "a string", item);
                }
                Refusal? refusal = CheckChoice(item.AsText, itemPath, choices);
                if (refusal != null)
                {
                    return refusal;
                }
            }
            return null;
        }

        public override Json Schema()
        {
            Json items = Json.Object(("type", "string"), ("enum", Json.TextList(choices)));
            return WithDescription(Json.Object(("type", "array"), ("items", items)));
        }
    }

    internal sealed class KindListArg : Arg
    {
        private readonly IReadOnlyList<ArgVariant> variants;

        public KindListArg(string name, string description, IReadOnlyList<ArgVariant> variants) : base(name, description, false)
        {
            this.variants = variants;
        }

        public override Refusal? Check(Json value, string path)
        {
            if (value.Kind != JsonKind.List)
            {
                return WrongType(path, "a list of objects", value);
            }
            List<string> kinds = variants.Select(variant => variant.Kind).ToList();
            for (int i = 0; i < value.Items.Count; i++)
            {
                Json item = value.Items[i];
                string itemPath = path + "[" + i + "]";
                if (item.Kind != JsonKind.Object)
                {
                    return WrongType(itemPath, "an object with a `kind`", item);
                }
                Json? kind = item.Get("kind");
                if (kind == null)
                {
                    return new Refusal(
                        RefusalCode.MissingArgument,
                        "`" + itemPath + "` needs `kind`.",
                        "Pick a kind from: " + string.Join(", ", kinds) + ".");
                }
                if (kind.Kind != JsonKind.Text)
                {
                    return WrongType(itemPath + ".kind", "a string", kind);
                }
                Refusal? notAChoice = ChoiceListArg.CheckChoice(kind.AsText, itemPath + ".kind", kinds);
                if (notAChoice != null)
                {
                    return notAChoice;
                }
                ArgVariant variant = variants.First(candidate => candidate.Kind == kind.AsText);
                List<Arg> variantArguments = new List<Arg> { new KindArg(variant.Kind) };
                variantArguments.AddRange(variant.Arguments);
                Refusal? refusal = ArgumentChecker.Check(variant.Kind, variantArguments, item, itemPath + ".");
                if (refusal != null)
                {
                    return refusal;
                }
            }
            return null;
        }

        public override Json Schema()
        {
            List<Json> choices = new List<Json>();
            foreach (ArgVariant variant in variants)
            {
                List<Arg> variantArguments = new List<Arg> { new KindArg(variant.Kind) };
                variantArguments.AddRange(variant.Arguments);
                Json schema = ArgumentChecker.ObjectSchema(variantArguments);
                schema.Set("description", variant.Description);
                choices.Add(schema);
            }
            return WithDescription(Json.Object(("type", "array"), ("items", Json.Object(("oneOf", Json.List(choices))))));
        }
    }

    internal sealed class KindArg : Arg
    {
        private readonly string kind;

        public KindArg(string kind) : base("kind", "The stop condition kind.", true)
        {
            this.kind = kind;
        }

        public override Refusal? Check(Json value, string path) => null;

        public override Json Schema() => Json.Object(("const", kind));
    }
}
