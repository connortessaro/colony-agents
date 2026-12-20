using System;
using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public static class ChatRequest
    {
        public const int MostReplyTokens = 2048;

        public static string Build(ModelSettings settings, string systemPrompt, string userMessage)
        {
            return BuildWithTools(settings, systemPrompt, userMessage, ToolSets.Pawn.Schema());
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
            switch (settings.Service)
            {
                case ModelService.Zai:
                    request["thinking"] = new JsonObject { ["type"] = "enabled" };
                    request["reasoning_effort"] = "low";
                    break;
                case ModelService.VercelAiGateway:
                    request["reasoning_effort"] = "low";
                    break;
                case ModelService.Other:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(settings), settings.Service, "a model service without reasoning settings");
            }
            return request.ToJsonString();
        }
    }
}
