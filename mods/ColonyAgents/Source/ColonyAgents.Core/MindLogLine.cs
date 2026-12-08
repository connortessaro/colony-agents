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

        public static string Day(int tick, DayRecord day)
        {
            var line = new JsonObject
            {
                ["tick"] = tick,
                ["kind"] = "day",
                ["dayEnded"] = day.Day,
                ["line"] = DayLog.Line(day),
            };
            return line.ToJsonString();
        }

        public static string Message(int tick, string from, string to, string text)
        {
            var line = new JsonObject
            {
                ["tick"] = tick,
                ["kind"] = "message",
                ["from"] = from,
                ["to"] = to,
                ["text"] = text,
            };
            return line.ToJsonString();
        }

        public static string Goal(int tick, GoalChange change)
        {
            string what = change.Ending == null ? "set" : change.Ending == GoalEnding.Done ? "done" : "dropped";
            var line = new JsonObject
            {
                ["tick"] = tick,
                ["kind"] = "goal",
                ["change"] = what,
                ["number"] = change.Goal.Number,
                ["term"] = change.Goal.Term == GoalTerm.Long ? "long" : "short",
                ["goal"] = change.Goal.Text,
                ["doneWhen"] = change.Goal.DoneWhen,
                ["setOnDay"] = change.Goal.SetOnDay,
                ["note"] = change.Note,
            };
            return line.ToJsonString();
        }
    }
}
