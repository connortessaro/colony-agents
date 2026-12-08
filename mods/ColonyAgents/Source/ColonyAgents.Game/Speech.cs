using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Speech
    {
        public static ActionResult Say(Pawn speaker, Say order, Func<Pawn, Mind> mindOf)
        {
            if (Hands.CannotActNow(speaker) is JobRefused cannotAct)
                return new Refused(cannotAct.Reason);
            List<Pawn> people = Find.Maps
                .SelectMany(map => map.mapPawns.AllPawnsSpawned)
                .Where(pawn => pawn.RaceProps.Humanlike && pawn.Name != null)
                .OrderByDescending(pawn => pawn.IsFreeColonist)
                .ThenByDescending(pawn => pawn.Map == speaker.Map)
                .ToList();
            IReadOnlyList<string> matching = NameMatching.Matching(order.To, people.Select(pawn => pawn.Name.ToStringShort).Distinct().ToList());
            if (matching.Count == 0)
                return new Refused(SpeechRules.NoOneNamed(order.To));
            if (matching.Count > 1)
                return new Refused(SpeechRules.SeveralNamed(order.To, matching));
            Pawn hearer = people.First(pawn => pawn.Name.ToStringShort == matching[0]);
            string hearerName = hearer.Name.ToStringShort;
            var facts = new SpeechFacts(
                SameMap: hearer.Map == speaker.Map,
                HearerIsFreeColonist: hearer.IsFreeColonist,
                HearerIsSpeaker: hearer == speaker,
                CellsAway: speaker.Position.DistanceTo(hearer.Position));
            string? refusal = SpeechRules.Refusal(hearerName, facts);
            if (refusal != null)
                return new Refused(refusal);
            string text = SpeechRules.Cut(order.Text);
            mindOf(hearer).Heard.Add(speaker.Name.ToStringShort, text);
            MoteMaker.ThrowText(speaker.DrawPos, speaker.Map, SafeText.Cap(text, MindsComponent.MostTextCharactersShown), MindsComponent.TextShownSeconds);
            return new Done(SpeechRules.Said(hearerName));
        }
    }
}
