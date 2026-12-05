using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public static class Telling
    {
        public static ActionResult Tell(List<Pawn> colonists, TellColonists order)
        {
            List<string> names = colonists.Select(pawn => pawn.Name.ToStringShort).ToList();
            if (!TellRules.TryHearers(order.To, names, out IReadOnlyList<string> hearers, out string refusal))
                return new Refused(refusal);
            string text = SpeechRules.Cut(order.Text);
            MindsComponent minds = Current.Game.GetComponent<MindsComponent>();
            foreach (Pawn hearer in colonists.Where(pawn => hearers.Contains(pawn.Name.ToStringShort)))
                minds.HearFromOverseer(hearer, text);
            string to = hearers.Count == names.Count && hearers.Count > 1 ? "everyone" : string.Join(", ", hearers);
            MindsComponent.WriteLog(MindLogLine.Message(Find.TickManager.TicksGame, OverseerComponent.Name, to, text));
            return new Done(TellRules.Told(hearers));
        }
    }
}
