using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public sealed record ShownDecision(int Tick, string Action, string Result, string Thought, string Ending);

    public sealed class DecisionHistory
    {
        public const int MostShown = 100;

        private readonly List<ShownDecision> oldestFirst = new List<ShownDecision>();

        public IReadOnlyList<ShownDecision> NewestFirst => Enumerable.Reverse(oldestFirst).ToList();

        public IReadOnlyList<ShownDecision> OldestFirst => oldestFirst;

        public void Add(ShownDecision decision)
        {
            oldestFirst.Add(decision with
            {
                Action = SafeText.WithoutInvalidXml(decision.Action),
                Result = SafeText.WithoutInvalidXml(decision.Result),
                Thought = SafeText.WithoutInvalidXml(decision.Thought),
            });
            while (oldestFirst.Count > MostShown)
                oldestFirst.RemoveAt(0);
        }

        public void AddSaved(IEnumerable<ShownDecision> saved)
        {
            foreach (ShownDecision decision in saved)
                Add(decision.Ending == JobEnding.StillRunning ? decision with { Ending = JobEnding.NotKnownAfterLoad } : decision);
        }

        public void EndRunning(string ending)
        {
            for (int index = 0; index < oldestFirst.Count; index++)
            {
                if (oldestFirst[index].Ending == JobEnding.StillRunning)
                    oldestFirst[index] = oldestFirst[index] with { Ending = ending };
            }
        }

        public static ShownDecision From(MindDecision decision, bool startedJob)
        {
            string thought = decision.Riders.Thought.Length > 0 ? decision.Riders.Thought : decision.ModelSaid;
            return new ShownDecision(decision.Tick, decision.Action, decision.Result, thought, startedJob ? JobEnding.StillRunning : "");
        }
    }
}
