using System;
using System.Globalization;
using System.Text;

namespace AgentBridge.Core
{
    public sealed class JsonParseError : Exception
    {
        public JsonParseError(string message, int position) : base(message + " at character " + position + ".")
        {
            Position = position;
        }

        public int Position { get; }
    }

    public sealed class JsonReader
    {
        private const int DeepestNesting = 64;

        private readonly string text;
        private int position;

        private JsonReader(string text)
        {
            this.text = text;
        }

        public static Json Parse(string text)
        {
            JsonReader reader = new JsonReader(text);
            reader.SkipSpace();
            Json value = reader.ReadValue(0);
            reader.SkipSpace();
            if (reader.position != text.Length)
            {
                throw reader.Error("Extra text after the JSON value");
            }
            return value;
        }

        private Json ReadValue(int depth)
        {
            if (depth > DeepestNesting)
            {
                throw Error("JSON nests deeper than " + DeepestNesting + " levels");
            }
            if (position >= text.Length)
            {
                throw Error("The JSON ends too early");
            }
            char next = text[position];
            switch (next)
            {
                case '{':
                    return ReadObject(depth);
                case '[':
                    return ReadList(depth);
                case '"':
                    return Json.Text(ReadText());
                case 't':
                    ReadWord("true");
                    return Json.Bool(true);
                case 'f':
                    ReadWord("false");
                    return Json.Bool(false);
                case 'n':
                    ReadWord("null");
                    return Json.Null;
                default:
                    if (next == '-' || (next >= '0' && next <= '9'))
                    {
                        return ReadNumber();
                    }
                    throw Error("Unexpected character '" + next + "'");
            }
        }

        private Json ReadObject(int depth)
        {
            Json result = Json.Object();
            position++;
            SkipSpace();
            if (TryRead('}'))
            {
                return result;
            }
            while (true)
            {
                SkipSpace();
                if (position >= text.Length || text[position] != '"')
                {
                    throw Error("Expected a quoted key");
                }
                string key = ReadText();
                SkipSpace();
                Expect(':');
                SkipSpace();
                result.Set(key, ReadValue(depth + 1));
                SkipSpace();
                if (TryRead('}'))
                {
                    return result;
                }
                Expect(',');
            }
        }

        private Json ReadList(int depth)
        {
            Json result = Json.List();
            position++;
            SkipSpace();
            if (TryRead(']'))
            {
                return result;
            }
            while (true)
            {
                SkipSpace();
                result.Add(ReadValue(depth + 1));
                SkipSpace();
                if (TryRead(']'))
                {
                    return result;
                }
                Expect(',');
            }
        }

        private string ReadText()
        {
            position++;
            StringBuilder builder = new StringBuilder();
            while (true)
            {
                if (position >= text.Length)
                {
                    throw Error("A string has no closing quote");
                }
                char next = text[position++];
                if (next == '"')
                {
                    return builder.ToString();
                }
                if (next < ' ')
                {
                    throw Error("A string holds a raw control character");
                }
                if (next != '\\')
                {
                    builder.Append(next);
                    continue;
                }
                if (position >= text.Length)
                {
                    throw Error("A string ends inside an escape");
                }
                char escape = text[position++];
                switch (escape)
                {
                    case '"': builder.Append('"'); break;
                    case '\\': builder.Append('\\'); break;
                    case '/': builder.Append('/'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'u': builder.Append(ReadHexCharacter()); break;
                    default: throw Error("Unknown escape \\" + escape);
                }
            }
        }

        private char ReadHexCharacter()
        {
            if (position + 4 > text.Length)
            {
                throw Error("A \\u escape needs four hex digits");
            }
            string digits = text.Substring(position, 4);
            if (!int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code))
            {
                throw Error("A \\u escape needs four hex digits");
            }
            position += 4;
            return (char)code;
        }

        private Json ReadNumber()
        {
            int start = position;
            TryRead('-');
            if (!TryRead('0') && !ReadDigits())
            {
                throw Error("A number needs a digit");
            }
            if (TryRead('.') && !ReadDigits())
            {
                throw Error("A number needs a digit after the point");
            }
            if (position < text.Length && (text[position] == 'e' || text[position] == 'E'))
            {
                position++;
                if (!TryRead('+'))
                {
                    TryRead('-');
                }
                if (!ReadDigits())
                {
                    throw Error("A number needs a digit in its exponent");
                }
            }
            string number = text.Substring(start, position - start);
            return Json.Number(double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture));
        }

        private bool ReadDigits()
        {
            int start = position;
            while (position < text.Length && text[position] >= '0' && text[position] <= '9')
            {
                position++;
            }
            return position > start;
        }

        private void ReadWord(string word)
        {
            if (string.CompareOrdinal(text, position, word, 0, word.Length) != 0)
            {
                throw Error("Unexpected word");
            }
            position += word.Length;
        }

        private void SkipSpace()
        {
            while (position < text.Length && (text[position] == ' ' || text[position] == '\t' || text[position] == '\n' || text[position] == '\r'))
            {
                position++;
            }
        }

        private bool TryRead(char wanted)
        {
            if (position < text.Length && text[position] == wanted)
            {
                position++;
                return true;
            }
            return false;
        }

        private void Expect(char wanted)
        {
            if (!TryRead(wanted))
            {
                throw Error("Expected '" + wanted + "'");
            }
        }

        private JsonParseError Error(string message) => new JsonParseError(message, position);
    }
}
