using System;
using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public static class OfferedTools
    {
        public static IReadOnlyList<string> Names(ColonistFacts colonist, ColonyFacts colony)
        {
            var names = new List<string>();
            foreach (string name in ActionTools.Names())
            {
                if (WorksNow(name, colonist, colony))
                    names.Add(name);
            }
            return names;
        }

        public static string Need(string name)
        {
            switch (name)
            {
                case "haul": return "an item in sight that is not forbidden";
                case "allow": return "a forbidden item in sight";
                case "equip": return "a weapon in sight";
                case "wear": return "clothing in sight";
                case "hunt": return "a ranged weapon in your hands and a wild animal in sight";
                case "flee": return "a hostile in sight";
                case "draft":
                case "attack":
                case "take_shelter": return "a hostile in sight, or being drafted";
                case "undraft": return "being drafted";
                case "bill": return "a bench on the map";
                case "say": return "another free colonist within " + (int)SpeechRules.MostCellsAway + " cells";
                default: return "";
            }
        }

        public static string Unlocks(string name)
        {
            switch (name)
            {
                case "designate": return "Unlocks wood from chop, food from harvest, a corpse from hunt and rock from mine.";
                case "build": return "A campfire unlocks cooking and warmth, a sleeping_spot a bed, a wall and a door a shelter.";
                case "zone": return "A stockpile unlocks hauling and a growing zone unlocks crops.";
                case "bill": return "Unlocks meals and crafted goods.";
                case "work": return "Unlocks the work types you set.";
                case "equip": return "Unlocks hunting and attacking at range.";
                case "wear": return "Unlocks warmth and armor.";
                case "allow": return "Unlocks eating, hauling and wearing that item.";
                case "hunt": return "Unlocks a corpse to butcher.";
                default: return "";
            }
        }

        private static bool WorksNow(string name, ColonistFacts colonist, ColonyFacts colony)
        {
            IReadOnlyList<SightedThing> inSight = colonist.InSight;
            switch (name)
            {
                case "haul": return Sees(inSight, thing => thing.Kind == "item" && !thing.Forbidden && !thing.InStorage);
                case "allow": return Sees(inSight, thing => thing.Forbidden);
                case "equip": return Sees(inSight, thing => thing.IsWeapon && !thing.Forbidden);
                case "wear": return Sees(inSight, thing => thing.IsApparel && !thing.Forbidden);
                case "hunt": return colonist.HoldsRangedWeapon && Sees(inSight, thing => thing.Kind == "animal");
                case "flee": return SeesAHostile(inSight);
                case "draft":
                case "attack":
                case "take_shelter": return SeesAHostile(inSight) || colonist.Drafted;
                case "undraft": return colonist.Drafted;
                case "bill": return colony.Benches.Count > 0;
                case "say": return colonist.OtherColonists.Any(other => CanHear(colonist, other));
                default: return true;
            }
        }

        private static bool Sees(IReadOnlyList<SightedThing> inSight, Func<SightedThing, bool> matches)
        {
            return inSight.Any(matches);
        }

        private static bool SeesAHostile(IReadOnlyList<SightedThing> inSight)
        {
            return Sees(inSight, thing => thing.Kind == "hostile");
        }

        private static bool CanHear(ColonistFacts colonist, OtherColonist other)
        {
            int cellsAway = ColonyText.CellsAway(colonist.CellX, colonist.CellZ, other.CellX, other.CellZ);
            return cellsAway <= (int)SpeechRules.MostCellsAway && !other.Downed && !other.Drafted;
        }
    }
}
