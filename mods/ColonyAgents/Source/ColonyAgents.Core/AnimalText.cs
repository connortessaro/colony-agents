using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public static class AnimalText
    {
        public const int MostKindsToTameShown = 6;
        public const int MostNamesShown = 4;

        public static string Section(AnimalFacts animals, IReadOnlyList<OverseenColonist> colonists)
        {
            List<OtherAnimal> tameable = animals.Others.Where(AnimalRules.CanBeTamed).ToList();
            if (animals.Owned.Count == 0 && tameable.Count == 0)
                return "";
            var text = new StringBuilder();
            AppendColonyAnimals(text, animals.Owned);
            if (animals.Pens.Count > 0 || animals.Owned.Any(animal => animal.NeedsPen))
                AppendPens(text, animals.Pens);
            if (animals.Owned.Count > 0)
                text.Append("Animal feed on the map: ").Append(animals.Hay).Append(" hay, ").Append(animals.Kibble)
                    .Append(" kibble; grazers also eat the grass where they live, and animals eat raw food from the stockpiles\n");
            AppendTameable(text, tameable);
            text.Append(HandlersLine(AnimalRules.Handlers(colonists))).Append('\n');
            return text.ToString();
        }

        public static string KindsWithNames(IReadOnlyList<ColonyAnimal> owned)
        {
            return string.Join(", ", owned.GroupBy(animal => animal.Kind).Select(kind => kind.Key + " x" + kind.Count() + NamesText(kind.ToList())));
        }

        private static void AppendColonyAnimals(StringBuilder text, IReadOnlyList<ColonyAnimal> owned)
        {
            text.Append("Colony animals: ").Append(owned.Count == 0 ? "none" : owned.Count.ToString()).Append('\n');
            foreach (IGrouping<string, ColonyAnimal> kind in owned.GroupBy(animal => animal.Kind))
            {
                List<ColonyAnimal> members = kind.ToList();
                var parts = new List<string> { members[0].Grazes ? "grazes" : "eats meat or kibble" };
                if (members[0].NeedsPen)
                    parts.Add("roams off without a pen: " + members.Count(animal => animal.InPen) + " in a pen, " + members.Count(animal => !animal.InPen) + " outside");
                AddCount(parts, members.Count(animal => animal.Hungry), "hungry");
                AddCount(parts, members.Count(animal => animal.Wounded), "wounded");
                AddNames(parts, "trained to haul", members.Where(animal => animal.Hauls));
                AddNames(parts, "trained to fight", members.Where(animal => animal.Fights));
                AddCount(parts, members.Count(animal => animal.MarkedToSlaughter), "marked to slaughter");
                AddCount(parts, members.Count(animal => animal.MarkedToRelease), "marked to release");
                text.Append("  ").Append(kind.Key).Append(" x").Append(members.Count).Append(NamesText(members)).Append(": ").Append(string.Join("; ", parts)).Append('\n');
            }
        }

        private static void AppendPens(StringBuilder text, IReadOnlyList<PenReading> pens)
        {
            if (pens.Count == 0)
            {
                text.Append("Animal pens: none; animals that roam wander off the map and eat the crops, so I build one with build_pen\n");
                return;
            }
            text.Append("Animal pens:\n");
            foreach (PenReading pen in pens)
                text.Append("  ").Append(pen.Name).Append(" at ").Append(AnimalRules.Cell(pen.X, pen.Z)).Append(": ")
                    .Append(pen.Enclosed ? "closed" : "not closed, so animals walk out until its fence is whole").Append('\n');
        }

        private static void AppendTameable(StringBuilder text, IReadOnlyList<OtherAnimal> tameable)
        {
            if (tameable.Count == 0)
                return;
            text.Append("Wild animals I can tame with tame, useful kinds first, then nearest first:\n");
            List<IGrouping<string, OtherAnimal>> kinds = tameable.GroupBy(animal => animal.Kind).OrderBy(kind => kind.First().GoodFor.Count == 0).ToList();
            foreach (IGrouping<string, OtherAnimal> kind in kinds.Take(MostKindsToTameShown))
            {
                OtherAnimal nearest = kind.First();
                var parts = new List<string> { "wildness " + AnimalRules.Percent(nearest.Wildness), "needs Animals skill " + nearest.SkillNeeded };
                if (nearest.ManhunterChance > 0)
                    parts.Add(AnimalRules.Percent(nearest.ManhunterChance) + " chance a failed try turns it manhunter");
                if (nearest.GoodFor.Count > 0)
                    parts.Add("good for " + string.Join(", ", nearest.GoodFor));
                AddCount(parts, kind.Count(animal => animal.MarkedToTame), "marked to tame");
                text.Append("  ").Append(kind.Key).Append(" x").Append(kind.Count()).Append(" nearest at ").Append(AnimalRules.Cell(nearest.X, nearest.Z))
                    .Append(": ").Append(string.Join("; ", parts)).Append('\n');
            }
            if (kinds.Count > MostKindsToTameShown)
                text.Append("  and ").Append(kinds.Count - MostKindsToTameShown).Append(" more kinds\n");
        }

        private static string HandlersLine(IReadOnlyList<Handler> handlers)
        {
            List<Handler> on = handlers.Where(handler => handler.HandlingOn).ToList();
            if (on.Count == 0)
                return "Handling work: nobody; handlers tame, train, rope animals into pens and slaughter them, so I give a colonist Handling with set_work";
            return "Handling work: " + string.Join(", ", on.Select(handler => handler.Name + " (Animals " + handler.AnimalsSkill + ")"));
        }

        private static string NamesText(IReadOnlyList<ColonyAnimal> members)
        {
            List<string> names = members.Where(animal => animal.Name.Length > 0).Select(animal => animal.Name).ToList();
            if (names.Count == 0)
                return "";
            string shown = string.Join(", ", names.Take(MostNamesShown));
            return names.Count > MostNamesShown ? " (" + shown + " and " + (names.Count - MostNamesShown) + " more)" : " (" + shown + ")";
        }

        private static void AddCount(List<string> parts, int count, string what)
        {
            if (count > 0)
                parts.Add(count + " " + what);
        }

        private static void AddNames(List<string> parts, string what, IEnumerable<ColonyAnimal> animals)
        {
            List<string> names = animals.Select(animal => animal.Name.Length > 0 ? animal.Name : "1 unnamed").ToList();
            if (names.Count > 0)
                parts.Add(what + ": " + string.Join(", ", names));
        }
    }
}
