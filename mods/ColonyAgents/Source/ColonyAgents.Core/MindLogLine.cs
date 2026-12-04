using System.Text.Json.Nodes;

namespace ColonyAgents.Core
{
    public sealed record MindDecision(
        int Tick,
        string Colonist,
        string Prompt,
        string Model,
        string Thinking,
        string ModelSaid,
        string Action,
        string Result,
        int LatencyMs,
        TokenUsage Usage,
        string Error,
        Riders Riders);

    public static class MindLogLine
    {
        public static string Build(MindDecision decision)
        {
            var line = new JsonObject
            {
                ["tick"] = decision.Tick,
                ["colonist"] = decision.Colonist,
                ["model"] = decision.Model,
                ["prompt"] = decision.Prompt,
                ["thinking"] = decision.Thinking,
                ["modelSaid"] = decision.ModelSaid,
                ["action"] = decision.Action,
                ["result"] = decision.Result,
                ["latencyMs"] = decision.LatencyMs,
                ["promptTokens"] = decision.Usage.PromptTokens,
                ["completionTokens"] = decision.Usage.CompletionTokens,
                ["error"] = decision.Error,
                ["thought"] = decision.Riders.Thought,
                ["plan"] = decision.Riders.Plan,
                ["aboutMe"] = decision.Riders.AboutMe,
            };
            return line.ToJsonString();
        }
    }
}
