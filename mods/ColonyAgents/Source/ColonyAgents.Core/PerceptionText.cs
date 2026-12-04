using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public static class PerceptionText
    {
        public static string Format(ColonistFacts facts)
        {
            var text = new StringBuilder();
            text.AppendLine("You are " + facts.Name + ", age " + facts.Age + ", standing at cell (" + facts.CellX + "," + facts.CellZ + ").");
            text.AppendLine("You are now: " + facts.CurrentJob);
            text.AppendLine("Backstory: " + JoinOrNone(facts.Backstories, "; "));
            text.AppendLine("Traits: " + JoinOrNone(facts.Traits, ", "));
            AppendHealth(text, facts);
            AppendBlock(text, "Needs:", facts.Needs.Select(need => need.Label + " " + need.Percent + "%"));
            AppendBlock(text, "Thoughts:", facts.Thoughts.Select(FormatThought));
            AppendBlock(text, "Skills:", facts.Skills.Select(FormatSkill));
            AppendBlock(text, "Relationships:", facts.Relationships.Select(FormatRelation));
            AppendBlock(text, "Gear:", facts.Gear.Select(gear => gear.Where + " " + WithCount(gear.Label, gear.Count)));
            AppendBlock(text, "In sight:", facts.InSight.Select(sighted => FormatSighted(facts, sighted)));
            return text.ToString();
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
            var entries = facts.Conditions.Select(FormatCondition).ToList();
            if (entries.Count == 0)
                entries.Add("none");
            if (facts.ImpairedCapacities.Count > 0)
                entries.Add("Impaired: " + string.Join(", ", facts.ImpairedCapacities.Select(capacity => capacity.Label + " " + capacity.Percent + "%")));
            AppendBlock(text, "Health " + facts.HealthPercent + "%:", entries);
        }

        private static string FormatCondition(ConditionReading condition)
        {
            string name = condition.BodyPart.Length > 0 ? condition.Label + " (" + condition.BodyPart + ")" : condition.Label;
            var flags = new List<string>();
            if (condition.Severity.Length > 0)
                flags.Add(condition.Severity);
            if (condition.Bleeding)
                flags.Add("bleeding");
            if (condition.NeedsTending)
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
            string opinion = relation.OtherName + ": opinion " + Signed(relation.Opinion, plusForZero: true);
            return relation.Relationship.Length > 0 ? opinion + ", " + relation.Relationship : opinion;
        }

        private static string FormatSighted(ColonistFacts facts, SightedThing sighted)
        {
            int distance = (int)Math.Round(Math.Sqrt(Math.Pow(sighted.CellX - facts.CellX, 2) + Math.Pow(sighted.CellZ - facts.CellZ, 2)), MidpointRounding.AwayFromZero);
            string away = distance == 0 ? "on your cell" : distance == 1 ? "1 cell away" : distance + " cells away";
            return WithCount(sighted.Label, sighted.Count) + " (" + sighted.Kind + ") at (" + sighted.CellX + "," + sighted.CellZ + "), " + away;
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
