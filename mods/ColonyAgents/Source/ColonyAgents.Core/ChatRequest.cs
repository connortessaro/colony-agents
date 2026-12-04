using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public static class ChatRequest
    {
        public const int MostReplyTokens = 2048;

        public static string Build(ModelSettings settings, string systemPrompt, string userMessage, bool personalActionsOnly = false, IReadOnlyList<string>? offeredNames = null, bool withUnlocks = false)
        {
            return BuildWithTools(settings, systemPrompt, userMessage, ActionTools.Build(personalActionsOnly, offeredNames, withUnlocks));
        }

        public static string BuildWithTools(ModelSettings settings, string systemPrompt, string userMessage, JsonArray tools)
        {
            var request = new JsonObject
            {
                ["model"] = settings.Model,
                ["messages"] = new JsonArray
                {
                    new JsonObject { ["role"] = "system", ["content"] = systemPrompt },
                    new JsonObject { ["role"] = "user", ["content"] = userMessage },
                },
                ["tools"] = tools,
                ["tool_choice"] = "auto",
                ["temperature"] = 0.6,
                ["max_tokens"] = MostReplyTokens,
                ["stream"] = false,
            };
            if (settings.IsZai)
            {
                request["thinking"] = new JsonObject { ["type"] = "enabled" };
                request["reasoning_effort"] = "low";
            }
            return request.ToJsonString();
        }
    }
}
