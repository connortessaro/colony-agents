using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record OrderRecord(ToolCall Call, ColonistAction? Action, ActionResult Result, string Thought)
    {
        public string ActionLine => Action?.Line ?? Call.Name + " " + Call.ArgumentsJson;
    }

    public static class OverseerReply
    {
        public const int MostOrdersPerTurn = 8;

        public static IReadOnlyList<OrderRecord> Handle(IReadOnlyList<ToolCall> calls, ToolSet offered, Func<ColonistAction, ActionResult> give)
        {
            var records = new List<OrderRecord>();
            foreach (ToolCall call in calls.Take(MostOrdersPerTurn))
            {
                string thought = ToolCallAction.ReadRiders(call).Thought;
                if (ToolCallAction.TryMake(call, offered, out ColonistAction? action, out string error))
                    records.Add(new OrderRecord(call, action, give(action), thought));
                else
                    records.Add(new OrderRecord(call, null, new Refused(error), thought));
            }
            return records;
        }
    }
}
