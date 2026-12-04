using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public sealed record MindDecision(
        int Tick,
        string Colonist,
        string Perception,
        string Model,
        string Thinking,
        string ModelSaid,
        string Action,
        string Result,
        int LatencyMs,
        TokenUsage Usage,
        string Error);

    public static class MindLogLine
    {
        public static string Build(MindDecision decision)
        {
            var line = new JsonObject
            {
                ["tick"] = decision.Tick,
                ["colonist"] = decision.Colonist,
                ["model"] = decision.Model,
                ["perception"] = decision.Perception,
                ["thinking"] = decision.Thinking,
                ["modelSaid"] = decision.ModelSaid,
                ["action"] = decision.Action,
                ["result"] = decision.Result,
                ["latencyMs"] = decision.LatencyMs,
                ["promptTokens"] = decision.Usage.PromptTokens,
                ["completionTokens"] = decision.Usage.CompletionTokens,
                ["error"] = decision.Error,
            };
            return line.ToJsonString();
        }
    }
}
