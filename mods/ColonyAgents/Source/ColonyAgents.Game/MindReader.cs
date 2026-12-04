using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class MindReader
    {
        private const int MostRelationshipsListed = 12;

        public static IReadOnlyList<ThoughtReading> Thoughts(Pawn pawn)
        {
            var readings = new List<ThoughtReading>();
            if (pawn.needs?.mood == null)
                return readings;
            ThoughtHandler thoughts = pawn.needs.mood.thoughts;
            var groups = new List<Thought>();
            thoughts.GetDistinctMoodThoughtGroups(groups);
            foreach (Thought group in groups)
            {
                var inGroup = new List<Thought>();
                thoughts.GetMoodThoughts(group, inGroup);
                if (inGroup.Count == 0)
                    continue;
                int offset = (int)Math.Round(inGroup.Sum(thought => thought.MoodOffset()), MidpointRounding.AwayFromZero);
                string label = ThoughtLabel.From(group.LabelCap, group.def.label, group.def.defName);
                readings.Add(new ThoughtReading(label, offset, inGroup.Count));
            }
            return readings.OrderBy(reading => reading.MoodOffset).ToList();
        }

        public static IReadOnlyList<RelationReading> Relationships(Pawn pawn)
        {
            if (pawn.relations == null)
                return Array.Empty<RelationReading>();
            var others = new List<Pawn>();
            if (pawn.MapHeld != null)
                others.AddRange(pawn.MapHeld.mapPawns.FreeColonists.Where(other => other != pawn));
            others.AddRange(pawn.relations.RelatedPawns.Where(other => other != pawn && !others.Contains(other) && other.RaceProps.Humanlike && !other.Dead));
            return others
                .Take(MostRelationshipsListed)
                .Select(other => new RelationReading(other.Name.ToStringShort, pawn.relations.OpinionOf(other), RelationshipLabels(pawn, other))
                {
                    InColony = other.IsColonist,
                    Reasons = OpinionReasons(pawn, other),
                })
                .ToList();
        }

        private static IReadOnlyList<OpinionReason> OpinionReasons(Pawn pawn, Pawn other)
        {
            var reasons = pawn.GetRelations(other)
                .Select(relation => new OpinionReason(relation.GetGenderSpecificLabelCap(other), relation.opinionOffset))
                .ToList();
            if (pawn.needs?.mood == null)
                return reasons;
            ThoughtHandler thoughts = pawn.needs.mood.thoughts;
            var socialThoughtGroups = new List<ISocialThought>();
            thoughts.GetDistinctSocialThoughtGroups(other, socialThoughtGroups);
            foreach (ISocialThought group in socialThoughtGroups)
                reasons.Add(new OpinionReason(((Thought)group).LabelCapSocial, thoughts.OpinionOffsetOfGroup(group, other)));
            return reasons;
        }

        private static string RelationshipLabels(Pawn pawn, Pawn other)
        {
            return string.Join(", ", pawn.GetRelations(other).Select(relation => relation.GetGenderSpecificLabel(other)));
        }
    }
}
