using System;
using System.Collections.Generic;
using System.Text.Json;

namespace ColonyAgents.Core
{
    public static class ModelReplyParser
    {
        public static ModelReply Parse(string body)
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(body);
            }
            catch (JsonException)
            {
                return new ReplyFailed("the reply is not JSON: " + Shorten(body));
            }
            using (document)
            {
                try
                {
                    return ReadRoot(document.RootElement, body);
                }
                catch (InvalidOperationException)
                {
                    return new ReplyFailed("the reply has an unexpected shape: " + Shorten(body));
                }
            }
        }

        private static ModelReply ReadRoot(JsonElement root, string body)
        {
            if (root.ValueKind != JsonValueKind.Object)
                return new ReplyFailed("the reply is not a JSON object: " + Shorten(body));
            string? serviceError = ServiceError(root);
            if (serviceError != null)
                return new ReplyFailed("the service said: " + serviceError);
            if (!root.TryGetProperty("choices", out JsonElement choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
                return new ReplyFailed("the reply has no choices");
            JsonElement first = choices[0];
            string finish = Text(first, "finish_reason");
            if (!first.TryGetProperty("message", out JsonElement message) || message.ValueKind != JsonValueKind.Object)
                return new ReplyFailed("the first choice has no message");
            TokenUsage usage = ReadUsage(root);
            string thinking = Text(message, "reasoning_content");
            List<ToolCall> calls = ToolCalls(message);
            if (calls.Count > 0)
                return new ChoseTool(calls[0], thinking, usage) { Calls = calls };
            string content = Text(message, "content");
            if (content.Length > 0)
                return new SaidOnly(content, thinking, usage);
            return new ReplyFailed("the reply has neither a tool call nor text (finish_reason: " + (finish.Length > 0 ? finish : "none") + ")");
        }

        private static string? ServiceError(JsonElement root)
        {
            if (root.TryGetProperty("error", out JsonElement error) && error.ValueKind != JsonValueKind.Null)
            {
                if (error.ValueKind == JsonValueKind.Object)
                    return Text(error, "message").Length > 0 ? Text(error, "message") : error.GetRawText();
                if (error.ToString().Length > 0)
                    return error.ToString();
            }
            if (!root.TryGetProperty("choices", out _) && root.TryGetProperty("message", out JsonElement message) && message.ValueKind == JsonValueKind.String)
                return message.GetString() ?? "";
            return null;
        }

        private static List<ToolCall> ToolCalls(JsonElement message)
        {
            var found = new List<ToolCall>();
            if (!message.TryGetProperty("tool_calls", out JsonElement calls) || calls.ValueKind != JsonValueKind.Array)
                return found;
            foreach (JsonElement call in calls.EnumerateArray())
            {
                if (!call.TryGetProperty("function", out JsonElement function) || function.ValueKind != JsonValueKind.Object)
                    continue;
                string name = Text(function, "name");
                if (name.Length == 0)
                    continue;
                string arguments = "{}";
                if (function.TryGetProperty("arguments", out JsonElement raw))
                    arguments = raw.ValueKind == JsonValueKind.String ? raw.GetString() ?? "{}" : raw.GetRawText();
                found.Add(new ToolCall(name, arguments));
            }
            return found;
        }

        private static TokenUsage ReadUsage(JsonElement root)
        {
            if (!root.TryGetProperty("usage", out JsonElement usage) || usage.ValueKind != JsonValueKind.Object)
                return new TokenUsage(0, 0);
            return new TokenUsage(Number(usage, "prompt_tokens"), Number(usage, "completion_tokens"));
        }

        private static int Number(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) ? number : 0;
        }

        private static string Text(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
        }

        private static string Shorten(string text)
        {
            string flat = text.Replace("\r", " ").Replace("\n", " ").Trim();
            return flat.Length <= 120 ? flat : flat.Substring(0, 120) + "...";
        }
    }
}
