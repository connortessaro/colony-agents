using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public static class PerceptionText
    {
        public const int MostThingsInSight = 30;
        public const int MostWoundGroupsInSight = 5;
        public const int MostFireCellsListed = 5;

        public static string Format(ColonistFacts facts)
        {
            var text = new StringBuilder();
            text.AppendLine("You are " + facts.Name + ", age " + facts.Age + ", standing at cell (" + facts.CellX + "," + facts.CellZ + ").");
            text.AppendLine("You are now: " + facts.CurrentJob);
            if (facts.Drafted)
                text.AppendLine("You are drafted.");
            text.AppendLine("Backstory: " + JoinOrNone(facts.Backstories, "; "));
            text.AppendLine("Traits: " + JoinOrNone(facts.Traits, ", "));
            AppendHealth(text, facts);
            AppendBlock(text, "Needs:", facts.Needs.Select(FormatNeed));
            AppendBlock(text, "Thoughts:", facts.Thoughts.Select(FormatThought));
            AppendBlock(text, "Skills:", facts.Skills.Select(FormatSkill));
            AppendBlock(text, "Relationships:", facts.Relationships.Select(FormatRelation));
            AppendBlock(text, "Other colonists:", OtherColonists.Lines(facts.OtherColonists, facts.CellX, facts.CellZ));
            AppendBlock(text, "Gear:", facts.Gear.Select(gear => gear.Where + " " + WithCount(gear.Label, gear.Count)));
            if (facts.Comfort is ComfortRange comfort)
                text.AppendLine("Comfortable temperature in your gear: " + comfort.MinCelsius + "C to " + comfort.MaxCelsius + "C");
            if (facts.Standing is StandingPlace standing)
                text.AppendLine("Where you stand: " + StandingText(standing));
            AppendBlock(text, "In sight:", InSightLines(facts));
            WorkAndNeedsText.Append(text, facts);
            ColonyViewText.Append(text, facts);
            ResearchRules.Append(text, facts);
            text.AppendLine("Time: " + ColonyText.TimeText(facts.Colony));
            if (facts.Colony.Seasons is SeasonOutlook seasons)
                text.AppendLine("Seasons: " + SeasonText.Line(seasons));
            text.AppendLine("Weather: " + ColonyText.WeatherText(facts.Colony));
            return text.ToString();
        }

        private static string StandingText(StandingPlace standing)
        {
            switch (standing)
            {
                case StandingOutdoors outdoors:
                    return "outdoors, " + outdoors.Celsius + "C";
                case StandingInRoom room:
                    return "indoors, in a room of " + room.Cells + " cells at " + room.Celsius + "C";
                default:
                    throw new ArgumentOutOfRangeException(nameof(standing), standing, "no text for this place");
            }
        }

        private static string JoinOrNone(IReadOnlyList<string> items, string separator)
        {
            return items.Count == 0 ? "none" : string.Join(separator, items);
        }

        private static void AppendBlock(StringBuilder text, string header, IEnumerable<string> entries)
        {
            text.AppendLine(header);
            List<string> lines = entries.ToList();
            if (lines.Count == 0)
                lines.Add("none");
            foreach (string line in lines)
                text.AppendLine("  " + line);
        }

        private static void AppendHealth(StringBuilder text, ColonistFacts facts)
        {
            var entries = GroupedConditions(facts.Conditions).ToList();
            if (entries.Count == 0)
                entries.Add("none");
            if (facts.ImpairedCapacities.Count > 0)
                entries.Add("Impaired: " + string.Join(", ", facts.ImpairedCapacities.Select(capacity => capacity.Label + " " + capacity.Percent + "%")));
            AppendBlock(text, "Health " + facts.HealthPercent + "%:", entries);
        }

        private static string FormatNeed(NeedReading need)
        {
            string level = need.Label + " " + need.Percent + "%";
            if (need.BreakThresholds is not MoodBreakThresholds breaks)
                return level;
            return level + " (a mental break can start below " + breaks.MinorPercent + "% minor, " + breaks.MajorPercent + "% major, " + breaks.ExtremePercent + "% extreme)";
        }

        private static IEnumerable<string> GroupedConditions(IEnumerable<ConditionReading> conditions)
        {
            return conditions
                .GroupBy(condition => (condition.Label, condition.BodyPart))
                .Select(group => FormatConditionGroup(group.ToList()));
        }

        private static string FormatConditionGroup(List<ConditionReading> sameLabelAndPart)
        {
            ConditionReading first = sameLabelAndPart[0];
            string name = first.BodyPart.Length > 0 ? first.Label + " (" + first.BodyPart + ")" : first.Label;
            if (sameLabelAndPart.Count > 1)
                name += " x" + sameLabelAndPart.Count;
            var flags = new List<string>();
            if (first.Severity.Length > 0 && sameLabelAndPart.All(condition => condition.Severity == first.Severity))
                flags.Add(first.Severity);
            if (sameLabelAndPart.Any(condition => condition.Bleeding))
                flags.Add("bleeding");
            if (sameLabelAndPart.Any(condition => condition.NeedsTending))
                flags.Add("needs tending");
            return flags.Count == 0 ? name : name + ": " + string.Join(", ", flags);
        }

        private static string FormatThought(ThoughtReading thought)
        {
            string stack = thought.Count > 1 ? " (x" + thought.Count + ")" : "";
            return Signed(thought.MoodOffset, plusForZero: false) + " " + thought.Label + stack;
        }

        private static string FormatSkill(SkillReading skill)
        {
            if (skill.CannotDo)
                return skill.Name + ": cannot do";
            return skill.Passion.Length > 0 ? skill.Name + " " + skill.Level + ", " + skill.Passion : skill.Name + " " + skill.Level;
        }

        private static string FormatRelation(RelationReading relation)
        {
            var parts = new List<string> { relation.OtherName + ": opinion " + Signed(relation.Opinion, plusForZero: true) };
            if (relation.Relationship.Length > 0)
                parts.Add(relation.Relationship);
            if (!relation.InColony)
                parts.Add("not in the colony");
            OpinionReason? strongest = relation.Reasons
                .Where(reason => reason.Offset != 0)
                .OrderByDescending(reason => Math.Abs(reason.Offset))
                .FirstOrDefault();
            if (strongest != null)
                parts.Add("top reason: " + ColonyText.Shorten(strongest.Label) + " " + Signed(strongest.Offset, plusForZero: true));
            return string.Join(", ", parts);
        }

        private static IEnumerable<string> InSightLines(ColonistFacts facts)
        {
            List<SightedThing> fires = facts.InSight
                .Where(IsFire)
                .OrderBy(fire => DistanceFromColonist(facts, fire))
                .ToList();
            if (fires.Count > 0)
                yield return FireLine(facts, fires);
            List<SightedThing> inOrder = facts.InSight
                .Where(sighted => !sighted.StoneChunk && !IsFire(sighted))
                .OrderBy(sighted => ListingRank(sighted.Kind))
                .ThenBy(sighted => DistanceFromColonist(facts, sighted))
                .ToList();
            List<SightedThing> nearest = inOrder.Take(MostThingsInSight).ToList();
            var onAnEarlierLine = new bool[nearest.Count];
            for (int index = 0; index < nearest.Count; index++)
            {
                if (onAnEarlierLine[index])
                    continue;
                var thingsOnTheLine = new List<SightedThing> { nearest[index] };
                if (CanShareALine(nearest[index]))
                {
                    for (int later = index + 1; later < nearest.Count; later++)
                    {
                        if (ReadsTheSame(nearest[index], nearest[later]))
                        {
                            thingsOnTheLine.Add(nearest[later]);
                            onAnEarlierLine[later] = true;
                        }
                    }
                }
                yield return FormatSighted(facts, thingsOnTheLine);
            }
            int leftOut = inOrder.Count - nearest.Count;
            if (leftOut > 0)
                yield return "and " + leftOut + " more";
        }

        private static bool IsFire(SightedThing sighted)
        {
            return sighted.Kind == "fire";
        }

        private static string FireLine(ColonistFacts facts, List<SightedThing> nearestFirst)
        {
            string cells = string.Join(", ", nearestFirst.Take(MostFireCellsListed).Select(fire => "(" + fire.CellX + "," + fire.CellZ + ")"));
            int unlisted = nearestFirst.Count - MostFireCellsListed;
            string more = unlisted > 0 ? " and " + unlisted + " more burning " + (unlisted == 1 ? "cell" : "cells") : "";
            return "Fire at " + cells + more + ", " + DistanceText(facts, nearestFirst);
        }

        private static bool CanShareALine(SightedThing sighted)
        {
            return sighted.Kind == "item" || sighted.Kind == "tree" || sighted.Kind == "building";
        }

        private static bool ReadsTheSame(SightedThing first, SightedThing other)
        {
            return first.Kind == other.Kind && first.Label == other.Label && first.Count == other.Count && first.InStorage == other.InStorage;
        }

        private static int DistanceFromColonist(ColonistFacts facts, SightedThing sighted)
        {
            return ColonyText.CellsAway(facts.CellX, facts.CellZ, sighted.CellX, sighted.CellZ);
        }

        private static int ListingRank(string kind)
        {
            switch (kind)
            {
                case "building": return 2;
                case "tree": return 2;
                case "item": return 1;
                default: return 0;
            }
        }

        private static string FormatSighted(ColonistFacts facts, List<SightedThing> thingsOnTheLine)
        {
            SightedThing first = thingsOnTheLine[0];
            string cells = string.Join(", ", thingsOnTheLine.Select(thing => "(" + thing.CellX + "," + thing.CellZ + ")"));
            string label = WithoutAngleBracketTags(first.Label);
            string kind = " (" + first.Kind + ")";
            string seen = WithCount(label, first.Count) + (label.EndsWith(kind) ? "" : kind) + " at " + cells + ", " + DistanceText(facts, thingsOnTheLine);
            if (first.InStorage)
                seen += ", in storage";
            if (first.Job.Length > 0)
                seen += ". Now: " + first.Job.TrimEnd('.');
            List<string> wounds = GroupedConditions(first.Wounds).ToList();
            if (wounds.Count > 0)
                seen += ". Wounds: " + string.Join("; ", ColonyText.Capped(wounds, MostWoundGroupsInSight));
            return seen;
        }

        private static string DistanceText(ColonistFacts facts, List<SightedThing> thingsOnTheLine)
        {
            List<int> distances = thingsOnTheLine.Select(thing => DistanceFromColonist(facts, thing)).ToList();
            int nearest = distances.Min();
            int farthest = distances.Max();
            return nearest == farthest ? ColonyText.AwayText(nearest) : nearest + " to " + ColonyText.AwayText(farthest);
        }

        private static string WithoutAngleBracketTags(string text)
        {
            if (text.IndexOf('<') < 0)
                return text;
            var plain = new StringBuilder();
            int copiedUpTo = 0;
            while (copiedUpTo < text.Length)
            {
                int tagStart = text.IndexOf('<', copiedUpTo);
                if (tagStart < 0)
                    break;
                int tagEnd = text.IndexOf('>', tagStart);
                if (tagEnd < 0)
                    break;
                plain.Append(text, copiedUpTo, tagStart - copiedUpTo);
                copiedUpTo = tagEnd + 1;
            }
            return plain.Append(text, copiedUpTo, text.Length - copiedUpTo).ToString();
        }

        private static string WithCount(string label, int count)
        {
            return count > 1 ? label + " x" + count : label;
        }

        private static string Signed(int value, bool plusForZero)
        {
            if (value > 0 || (value == 0 && plusForZero))
                return "+" + value;
            return value.ToString();
        }
    }
}
