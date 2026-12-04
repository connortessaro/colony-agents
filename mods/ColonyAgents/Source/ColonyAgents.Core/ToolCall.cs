using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record ToolCall(string Name, string ArgumentsJson);

    public sealed record Riders(string Thought, string Plan, string AboutMe);

    public sealed record TokenUsage(int PromptTokens, int CompletionTokens);

    public abstract record ModelReply;

    public sealed record ChoseTool(ToolCall Call, string Thinking, TokenUsage Usage) : ModelReply
    {
        public IReadOnlyList<ToolCall> Calls { get; init; } = new[] { Call };
    }

    public sealed record SaidOnly(string Text, string Thinking, TokenUsage Usage) : ModelReply;

    public sealed record ReplyFailed(string Reason) : ModelReply;
}
