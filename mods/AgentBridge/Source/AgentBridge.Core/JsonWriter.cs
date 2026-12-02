using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AgentBridge.Core
{
    public static class JsonWriter
    {
        private static readonly Regex RichTextTag = new Regex(
            "</?(color|b|i|size|material|quad|sprite)(=[^>]*)?>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Write(Json value)
        {
            StringBuilder builder = new StringBuilder();
            WriteValue(builder, value);
            return builder.ToString();
        }

        public static string StripRichText(string text) => RichTextTag.Replace(text, "");

        private static void WriteValue(StringBuilder builder, Json value)
        {
            switch (value.Kind)
            {
                case JsonKind.Null:
                    builder.Append("null");
                    break;
                case JsonKind.Bool:
                    builder.Append(value.AsBool ? "true" : "false");
                    break;
                case JsonKind.Number:
                    WriteNumber(builder, value.AsNumber);
                    break;
                case JsonKind.Text:
                    WriteText(builder, StripRichText(value.AsText));
                    break;
                case JsonKind.List:
                    WriteList(builder, value.Items);
                    break;
                case JsonKind.Object:
                    WriteObject(builder, value.Fields);
                    break;
            }
        }

        private static void WriteNumber(StringBuilder builder, double number)
        {
            if (double.IsNaN(number) || double.IsInfinity(number))
            {
                builder.Append("null");
                return;
            }
            builder.Append(number.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void WriteList(StringBuilder builder, IReadOnlyList<Json> items)
        {
            builder.Append('[');
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }
                WriteValue(builder, items[i]);
            }
            builder.Append(']');
        }

        private static void WriteObject(StringBuilder builder, IReadOnlyList<KeyValuePair<string, Json>> fields)
        {
            builder.Append('{');
            for (int i = 0; i < fields.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }
                WriteText(builder, fields[i].Key);
                builder.Append(':');
                WriteValue(builder, fields[i].Value);
            }
            builder.Append('}');
        }

        private static void WriteText(StringBuilder builder, string text)
        {
            builder.Append('"');
            foreach (char character in text)
            {
                switch (character)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    default:
                        if (character < ' ')
                        {
                            builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(character);
                        }
                        break;
                }
            }
            builder.Append('"');
        }
    }
}
