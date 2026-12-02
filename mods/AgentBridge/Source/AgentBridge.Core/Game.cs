using System;

namespace AgentBridge.Core
{
    public sealed class ToolResult
    {
        private ToolResult(Json? body, Refusal? refusal)
        {
            Body = body;
            Refusal = refusal;
        }

        public Json? Body { get; }

        public Refusal? Refusal { get; }

        public static ToolResult Done(Json body) => new ToolResult(body, null);

        public static ToolResult Refused(Refusal refusal) => new ToolResult(null, refusal);
    }

    public interface IGame
    {
        ClockSeen ReadClock();

        void Run(string tool, Json arguments, Action<ToolResult> answer);
    }
}
