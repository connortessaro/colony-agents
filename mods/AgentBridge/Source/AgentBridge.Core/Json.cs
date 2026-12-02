using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public enum JsonKind
    {
        Null,
        Bool,
        Number,
        Text,
        List,
        Object,
    }

    public sealed class Json
    {
        public static readonly Json Null = new Json(JsonKind.Null);

        private readonly bool boolValue;
        private readonly double numberValue;
        private readonly string textValue = "";
        private readonly List<Json> items = new List<Json>();
        private readonly List<KeyValuePair<string, Json>> fields = new List<KeyValuePair<string, Json>>();

        private Json(JsonKind kind)
        {
            Kind = kind;
        }

        private Json(bool value) : this(JsonKind.Bool)
        {
            boolValue = value;
        }

        private Json(double value) : this(JsonKind.Number)
        {
            numberValue = value;
        }

        private Json(string value) : this(JsonKind.Text)
        {
            textValue = value;
        }

        public JsonKind Kind { get; }

        public bool IsNull => Kind == JsonKind.Null;

        public bool AsBool => Kind == JsonKind.Bool ? boolValue : throw WrongKind(JsonKind.Bool);

        public double AsNumber => Kind == JsonKind.Number ? numberValue : throw WrongKind(JsonKind.Number);

        public string AsText => Kind == JsonKind.Text ? textValue : throw WrongKind(JsonKind.Text);

        public IReadOnlyList<Json> Items => Kind == JsonKind.List ? items : throw WrongKind(JsonKind.List);

        public IReadOnlyList<KeyValuePair<string, Json>> Fields => Kind == JsonKind.Object ? fields : throw WrongKind(JsonKind.Object);

        public static Json Bool(bool value) => new Json(value);

        public static Json Number(double value) => new Json(value);

        public static Json Text(string? value) => value == null ? Null : new Json(value);

        public static Json List(IEnumerable<Json> values)
        {
            Json list = new Json(JsonKind.List);
            list.items.AddRange(values);
            return list;
        }

        public static Json List(params Json[] values) => List((IEnumerable<Json>)values);

        public static Json TextList(IEnumerable<string> values) => List(values.Select(Text));

        public static Json Object(params (string Key, Json Value)[] values)
        {
            Json json = new Json(JsonKind.Object);
            foreach ((string key, Json value) in values)
            {
                json.Set(key, value);
            }
            return json;
        }

        public Json Set(string key, Json value)
        {
            if (Kind != JsonKind.Object)
            {
                throw WrongKind(JsonKind.Object);
            }
            int index = fields.FindIndex(field => field.Key == key);
            KeyValuePair<string, Json> field = new KeyValuePair<string, Json>(key, value ?? Null);
            if (index >= 0)
            {
                fields[index] = field;
            }
            else
            {
                fields.Add(field);
            }
            return this;
        }

        public Json Add(Json value)
        {
            if (Kind != JsonKind.List)
            {
                throw WrongKind(JsonKind.List);
            }
            items.Add(value ?? Null);
            return this;
        }

        public Json? Get(string key)
        {
            if (Kind != JsonKind.Object)
            {
                return null;
            }
            foreach (KeyValuePair<string, Json> field in fields)
            {
                if (field.Key == key)
                {
                    return field.Value;
                }
            }
            return null;
        }

        public bool Has(string key) => Get(key) != null;

        public string? TextOrNull(string key)
        {
            Json? value = Get(key);
            return value != null && value.Kind == JsonKind.Text ? value.textValue : null;
        }

        public double? NumberOrNull(string key)
        {
            Json? value = Get(key);
            return value != null && value.Kind == JsonKind.Number ? value.numberValue : (double?)null;
        }

        public override string ToString() => JsonWriter.Write(this);

        public static implicit operator Json(bool value) => Bool(value);

        public static implicit operator Json(int value) => Number(value);

        public static implicit operator Json(long value) => Number(value);

        public static implicit operator Json(double value) => Number(value);

        public static implicit operator Json(string? value) => Text(value);

        public static implicit operator Json(int? value) => value.HasValue ? Number(value.Value) : Null;

        public static implicit operator Json(double? value) => value.HasValue ? Number(value.Value) : Null;

        public static implicit operator Json(bool? value) => value.HasValue ? Bool(value.Value) : Null;

        private InvalidOperationException WrongKind(JsonKind wanted)
        {
            return new InvalidOperationException("This JSON value is " + Kind + ", not " + wanted + ".");
        }
    }
}
