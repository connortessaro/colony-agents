using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ColonyAgents.Core
{
    public sealed record OverseenColonist(string Name, int Age, string Job, int FoodPercent, int MoodPercent, int HealthPercent)
    {
        public IReadOnlyList<string> Traits { get; init; } = Array.Empty<string>();
        public IReadOnlyList<SkillReading> Skills { get; init; } = Array.Empty<SkillReading>();
        public IReadOnlyList<WorkPriorityReading> Work { get; init; } = Array.Empty<WorkPriorityReading>();
        public HeldWeapon? Weapon { get; init; }
        public bool CanDoViolence { get; init; } = true;
        public bool CanShoot { get; init; } = true;
        public bool Downed { get; init; }
        public BedKind Bed { get; init; }
        public IReadOnlyList<CareCondition> Conditions { get; init; } = Array.Empty<CareCondition>();
        public int? HoursUntilBleedingOut { get; init; }
        public int X { get; init; }
        public int Z { get; init; }
        public bool Drafted { get; init; }
        public int? RoundsLeft { get; init; }
    }

    public sealed record LooseWeapon(string Label, int CellX, int CellZ, bool IsRanged)
    {
        public bool NeedsAmmo { get; init; }
        public int AmmoOnMap { get; init; }
    }

    public sealed record FoodEaters(int Colonists, int Prisoners, int Animals);

    public sealed record OverseerFacts(IReadOnlyList<OverseenColonist> Colonists, ColonyFacts Colony, int CenterX, int CenterZ)
    {
        public double FoodNutrition { get; init; }
        public double ForbiddenFoodNutrition { get; init; }
        public double FoodNutritionPerDay { get; init; }
        public int PrisonersEating { get; init; }
        public int AnimalsEatingStoredFood { get; init; }
        public IReadOnlyList<SoilPatch> Soil { get; init; } = Array.Empty<SoilPatch>();
        public IReadOnlyList<OverseenHostile> Hostiles { get; init; } = Array.Empty<OverseenHostile>();
        public IReadOnlyList<string> Defenders { get; init; } = Array.Empty<string>();
        public IReadOnlyList<DefenseReading> Defenses { get; init; } = Array.Empty<DefenseReading>();
        public IReadOnlyList<RoomReading> EnclosedRooms { get; init; } = Array.Empty<RoomReading>();
        public IReadOnlyList<LooseWeapon> Weapons { get; init; } = Array.Empty<LooseWeapon>();
        public IReadOnlyList<OpenEvent> Events { get; init; } = Array.Empty<OpenEvent>();
        public IReadOnlyList<RecentLetter> RecentLetters { get; init; } = Array.Empty<RecentLetter>();
        public IReadOnlyList<Buildable> CanBuild { get; init; } = Array.Empty<Buildable>();
        public IReadOnlyList<MaterialAmount> StuffOnMap { get; init; } = Array.Empty<MaterialAmount>();
        public IReadOnlyList<Trouble> Troubles { get; init; } = Array.Empty<Trouble>();
        public IReadOnlyList<MaterialAmount> Medicine { get; init; } = Array.Empty<MaterialAmount>();
        public IReadOnlyList<BedReading> Beds { get; init; } = Array.Empty<BedReading>();
        public ResearchFacts? Research { get; init; }
        public IReadOnlyList<PowerNetReading> PowerNets { get; init; } = Array.Empty<PowerNetReading>();
        public IReadOnlyList<UnpoweredBuilding> Unpowered { get; init; } = Array.Empty<UnpoweredBuilding>();
        public TemperatureFacts? Temperatures { get; init; }
        public RoutineFacts? Routines { get; init; }
        public ClothingFacts? Clothing { get; init; }
        public PrisonFacts Prison { get; init; } = PrisonFacts.None;
        public MoodFacts? Moods { get; init; }
        public AnimalFacts Animals { get; init; } = AnimalFacts.None;
        public IReadOnlyList<TraderFacts> Traders { get; init; } = Array.Empty<TraderFacts>();
    }

    public sealed record OverseerMemory(IReadOnlyList<DecisionNote> Orders)
    {
        public IReadOnlyList<Goal> Goals { get; init; } = Array.Empty<Goal>();
        public int Today { get; init; } = 1;
        public IReadOnlyList<string> OrderProgress { get; init; } = Array.Empty<string>();
        public IReadOnlyList<DayRecord> Days { get; init; } = Array.Empty<DayRecord>();
        public IReadOnlyList<ToldOverseer> FromColonists { get; init; } = Array.Empty<ToldOverseer>();
    }

    public static class OverseerText
    {
        public const int MostWeaponsShown = 10;

        private static readonly string WithoutTalkingToColonists =
            "I am the overseer of a RimWorld colony, in the place of the player. I do not live in the colony: the colonists live their own lives and do the work. I decide what the colony works on: zones, the farm, buildings, bills, what to mark for chopping, harvesting, hunting and mining, each colonist's work priorities, and which colonist carries which weapon. Everything I know is in the text I am given.\n" +
            "\n" +
            "Each turn I give orders by calling tools, several at once when the colony needs several things, or I call wait when nothing needs to change. Every tool call carries thought, which is why I give that order, in one sentence.\n" +
            "\n" +
            "I keep goals under My goals: with set_goal I set a long-term goal for the season and short-term goals for the next day or two, each with what I will see in the game when it is done, and I work toward them every turn. When the game shows a goal is reached I close it with close_goal as done, and I drop a goal that no longer makes sense. Under " + OrderOutcomes.Header.TrimEnd(':') + " the game tells me how my buildings, bills, stockpiles and research are coming along; when one has made no progress I fix the cause it names instead of giving the same order again. Under " + DayLog.Header.TrimEnd(':') + " I read what happened on earlier days, so I learn from raids, injuries and deaths.\n" +
            "\n" +
            "Keeping every colonist alive and fed comes first: food for the coming days, then shelter and beds, then comfort. Food runs out; a farm takes about a week to give its first harvest. I give work to the colonists who are good at it and like it. Cells are written (x,z). I use labels and cells exactly as they appear in the text. With build I can place any building listed under " + BuildCatalog.Header + ", from beds, stoves and coolers to research benches and turrets; I name a material only when I want a particular one. Research unlocks better buildings: I pick a project with research, make sure the colony has a research bench, and give a colonist Research work. Under my last orders, a refusal shows its reason, and I do not repeat a refused order unchanged.\n" +
            "\n" +
            "When hostiles are on the map, I call defend with a cell close to the base, between them and the colonists, so every colonist who can fight meets them together instead of one by one; defend and move put each fighter behind cover facing the hostiles when there is some near. Raiders come to the base, so I let them come instead of walking out to meet them, and I hold the spot: calling defend again moves every fighter out of cover, so I call it again only when the hostiles come from another side. Ranged fighters stand behind cover and melee fighters guard them; with move I pull a badly hurt fighter back, and with rescue and tend I carry the downed to bed and stop bleeding once it is safe or the hostiles are far. Between raids I build sandbags or turrets on the way raiders come. Drafted colonists do no other work; they stand down when I call stand_down or when no hostile is left.\n" +
            "\n" +
            "I plan the base before I build it: bedrooms side by side with build_room_row, a kitchen next to a freezer, and larger rooms with build_room placed against a room that stands so they share its wall. I lay a floor in every room with lay_floor, because floors make rooms cleaner and nicer to live in.\n" +
            "\n" +
            "Heaters, coolers, lamps and many benches need power: a generator, a battery for the surplus, and conduit to the buildings that need it, which connect_power lays once I have placed them with build. Power shows each net and the buildings on no net.\n" +
            "\n" +
            "Mental breaks wreck a colony. When a mood is low I read its thoughts under " + MoodText.Header + " and fix their cause before I schedule more joy: a table and chairs in a dining room, a bed in a private bedroom, floors, Cleaning work, art placed with install, recreation buildings, warmth.\n" +
            "\n" +
            "Winter and heat waves kill: I build heaters in rooms too cold for colonists, coolers in rooms too hot, and a cooler in a closed storeroom to make a freezer below 0 C where food keeps. With schedule I give colonists hours to sleep, work and rest, and with allowed_area and restrict I keep them indoors during a raid or a cold snap, then let them go with restrict anywhere.\n" +
            "\n" +
            "I dress colonists for the season with dress and apparel_policy: warm clothes such as a parka or tuque before the outdoor temperature drops below the comfortable range shown under Clothing, and armor for fighters; a bill at a tailoring bench makes what the stockpiles lack. When one of my orders was a mistake I undo it: cancel removes blueprints and frames, unmark removes marks, deconstruct takes down a finished building, and delete_area removes an allowed area.\n" +
            "\n" +
            "A downed, hurt or sick colonist needs a colonist with Doctor work at a high priority to carry them to bed and tend them. I mark one or two beds as medical with medical_bed so patients lie there, and I keep medicine on hand, because tending without medicine heals poorly.\n" +
            "\n" +
            "Traders visit: a caravan on the map, or a ship in orbit I reach through a powered comms console. With trade I buy what the colony lacks, such as medicine, components, food or weapons, and sell its surplus, keeping enough silver for medicine and components.\n" +
            "\n" +
            "An event such as a stranger asking to join waits under Events waiting for my answer, and nobody answers it but me: I answer it with answer_event before it expires. Accepting a joiner gives the colony one more worker and one more colonist to feed.\n" +
            "\n" +
            "Prisoners are how a small colony grows: after a raid I capture downed raiders worth having with capture, into a prisoner bed that prison_bed makes of a built bed in a closed room with a door. I set prisoner_interaction to recruit, keep a colonist on Warden work to feed them and talk them down, and remember that each prisoner eats.\n" +
            "\n" +
            "Animals give meat, milk, eggs and wool, and some haul or fight: I tame useful ones with tame when there is food for them, keep grazers in a pen made with build_pen, give a colonist Handling work, and slaughter the extra before winter when food is short.\n" +
            "\n" +
            "Cooked meals need a stockpile that accepts meals and has free cells; I keep one near the stove, set with accept and stockpile_priority. Colonists never touch forbidden items, so I unforbid the meals and other things the colony needs.";

        private static readonly string TalkingWithColonists =
            "\n\nWith tell I explain my plans and orders to one colonist or to everyone, or ask something of them. Under " + MessagesToOverseer.Header.TrimEnd(':') + " I read what colonists need or dislike and weigh it, though I decide the colony's work.";

        public static readonly string System = WithoutTalkingToColonists + TalkingWithColonists;

        public static string SystemFor(bool pawnMindsPlay)
        {
            return pawnMindsPlay ? System : WithoutTalkingToColonists;
        }

        public static string UserMessage(OverseerFacts facts, OverseerMemory memory)
        {
            var text = new StringBuilder();
            text.Append(GoalList.Section(memory.Goals, memory.Today)).Append("\n\n");
            text.Append(TroubleRules.Section(facts.Troubles)).Append('\n');
            text.Append(HostileText.Section(facts.Hostiles, facts.Colonists, facts.Defenders, facts.CenterX, facts.CenterZ));
            text.Append(DefensesText.Line(facts.Defenses)).Append("\n\n");
            text.Append(EventsText.Section(facts.Events, facts.RecentLetters)).Append('\n');
            string traders = TraderText.Section(facts.Traders);
            if (traders.Length > 0)
                text.Append(traders).Append("\n\n");
            text.Append("Colonists:\n");
            foreach (OverseenColonist colonist in facts.Colonists)
                AppendColonist(text, colonist);
            text.Append('\n');
            if (facts.Moods != null)
                text.Append(MoodText.Section(facts.Moods)).Append("\n\n");
            AppendLooseWeapons(text, facts.Weapons);
            text.Append('\n');
            text.Append(FoodLine(facts.FoodNutrition, facts.ForbiddenFoodNutrition, facts.FoodNutritionPerDay, new FoodEaters(facts.Colonists.Count, facts.PrisonersEating, facts.AnimalsEatingStoredFood))).Append("\n\n");
            text.Append(MedicalText.MedicineLine(facts.Medicine)).Append('\n');
            text.Append(MedicalText.BedsLine(facts.Beds)).Append("\n\n");
            text.Append(ShelterText.Line(facts.EnclosedRooms)).Append("\n\n");
            text.Append(PowerText.Section(facts.PowerNets, facts.Unpowered)).Append("\n\n");
            if (facts.Temperatures != null)
                text.Append(TemperatureText.Section(facts.Temperatures)).Append("\n\n");
            if (facts.Routines != null)
                text.Append(SchedulesAndAreasText.Section(facts.Routines)).Append("\n\n");
            if (facts.Clothing != null)
                text.Append(ClothingText.Section(facts.Clothing)).Append("\n\n");
            string prison = PrisonText.Section(facts.Prison, facts.Colonists);
            if (prison.Length > 0)
                text.Append(prison).Append('\n');
            string animals = AnimalText.Section(facts.Animals, facts.Colonists);
            if (animals.Length > 0)
                text.Append(animals).Append('\n');
            text.Append("Fertile soil with room for a farm:\n");
            if (facts.Soil.Count == 0)
                text.Append("  none seen\n");
            foreach (SoilPatch patch in facts.Soil)
                text.Append("  (").Append(patch.FromX).Append(',').Append(patch.FromZ).Append(") to (").Append(patch.ToX).Append(',').Append(patch.ToZ).Append("), ")
                    .Append(patch.UsableCells).Append(" cells, ").Append(patch.CellsAway).Append(" cells from the colony center\n");
            text.Append('\n');
            text.Append(ColonyText.Format(facts.Colony, facts.CenterX, facts.CenterZ).TrimEnd('\n', '\r')).Append("\n\n");
            text.Append(BuildCatalog.Section(facts.CanBuild, facts.StuffOnMap)).Append("\n\n");
            if (facts.Research != null)
                text.Append(ResearchRules.Section(facts.Research)).Append("\n\n");
            if (memory.Days.Count > 0)
                text.Append(DayLog.Section(memory.Days)).Append("\n\n");
            if (memory.OrderProgress.Count > 0)
                text.Append(OrderOutcomes.Section(memory.OrderProgress)).Append("\n\n");
            string fromColonists = MessagesToOverseer.Section(memory.FromColonists);
            if (fromColonists.Length > 0)
                text.Append(fromColonists).Append('\n');
            if (memory.Orders.Count == 0)
            {
                text.Append("I have not given any orders yet.\n");
            }
            else
            {
                text.Append("My last orders, oldest first:\n");
                foreach (DecisionNote order in memory.Orders)
                    text.Append("  ").Append(order.Times > 1 ? order.Action + " x" + order.Times : order.Action).Append(": ").Append(order.Result).Append('\n');
            }
            text.Append("\nGive your orders now by calling tools. Call several tools at once to give several orders.");
            return text.ToString();
        }

        public static string FoodLine(double nutrition, double forbiddenNutrition, double nutritionPerDay, FoodEaters eaters)
        {
            string forWhom = " for " + EatersText(eaters);
            string forbidden = forbiddenNutrition > 0 && nutritionPerDay > 0
                ? ", plus " + DaysText(forbiddenNutrition / nutritionPerDay) + " in forbidden food that colonists eat only after unforbid"
                : "";
            if (nutrition <= 0)
                return "Food: none left" + forWhom + forbidden;
            if (nutritionPerDay <= 0)
                return "Food: nobody is eating it";
            return "Food: " + DaysText(nutrition / nutritionPerDay) + " left" + forWhom + forbidden;
        }

        private static string DaysText(double days)
        {
            if (days < 1)
                return "less than 1 day";
            return "about " + (int)Math.Floor(days) + (days < 2 ? " day" : " days");
        }

        private static string EatersText(FoodEaters eaters)
        {
            var groups = new List<string> { Counted(eaters.Colonists, "colonist", "colonists") };
            if (eaters.Prisoners > 0)
                groups.Add(Counted(eaters.Prisoners, "prisoner", "prisoners"));
            if (eaters.Animals > 0)
                groups.Add(Counted(eaters.Animals, "animal", "animals"));
            string text = groups.Count == 1 ? groups[0] : string.Join(", ", groups.Take(groups.Count - 1)) + " and " + groups[groups.Count - 1];
            if (eaters.Animals > 0)
                text += " (animals that graze are not counted)";
            return text;
        }

        private static string Counted(int count, string one, string many)
        {
            return count + " " + (count == 1 ? one : many);
        }

        private static void AppendColonist(StringBuilder text, OverseenColonist colonist)
        {
            text.Append("  ").Append(colonist.Name).Append(", ").Append(colonist.Age).Append('.');
            if (colonist.Traits.Count > 0)
                text.Append(" Traits: ").Append(string.Join(", ", colonist.Traits)).Append('.');
            text.Append(" Now: ").Append(colonist.Job.TrimEnd('.')).Append('.');
            text.Append(" Food ").Append(colonist.FoodPercent).Append("%, mood ").Append(colonist.MoodPercent).Append("%, health ").Append(colonist.HealthPercent).Append("%.\n");
            List<string> skills = colonist.Skills.Where(skill => !skill.CannotDo)
                .OrderByDescending(skill => skill.Level)
                .Select(skill => skill.Passion.Length > 0 ? skill.Name + " " + skill.Level + " (" + skill.Passion + ")" : skill.Name + " " + skill.Level)
                .ToList();
            List<string> cannot = colonist.Skills.Where(skill => skill.CannotDo).Select(skill => skill.Name).ToList();
            text.Append("    Skills: ").Append(string.Join(", ", skills));
            if (cannot.Count > 0)
                text.Append("; cannot do: ").Append(string.Join(", ", cannot));
            text.Append('\n');
            text.Append("    Work: ").Append(WorkLine(colonist.Work)).Append('\n');
            text.Append("    Weapon: ").Append(WeaponText(colonist.Weapon)).Append(". ").Append(FightText(colonist)).Append(".\n");
            string? health = MedicalText.HealthLine(colonist);
            if (health != null)
                text.Append("    ").Append(health).Append('\n');
        }

        private static string WeaponText(HeldWeapon? weapon)
        {
            if (weapon == null)
                return "no weapon";
            if (!weapon.IsRanged)
                return weapon.Label + ", melee";
            return weapon.Label + (weapon.HasAmmo ? ", ranged, has ammo" : ", ranged, no ammo");
        }

        private static string FightText(OverseenColonist colonist)
        {
            if (!colonist.CanDoViolence)
                return "Cannot fight: incapable of violence";
            if (!colonist.CanShoot)
                return "Can fight in melee only: incapable of shooting";
            return "Can shoot and fight in melee";
        }

        private static void AppendLooseWeapons(StringBuilder text, IReadOnlyList<LooseWeapon> weapons)
        {
            text.Append("Weapons lying on the home map:\n");
            if (weapons.Count == 0)
                text.Append("  none seen\n");
            foreach (LooseWeapon weapon in weapons.Take(MostWeaponsShown))
                text.Append("  ").Append(weapon.Label).Append(" at (").Append(weapon.CellX).Append(',').Append(weapon.CellZ).Append("), ").Append(LooseWeaponKind(weapon)).Append('\n');
            if (weapons.Count > MostWeaponsShown)
                text.Append("  and ").Append(weapons.Count - MostWeaponsShown).Append(" more\n");
        }

        private static string LooseWeaponKind(LooseWeapon weapon)
        {
            if (!weapon.IsRanged)
                return "melee";
            if (!weapon.NeedsAmmo)
                return "ranged";
            return weapon.AmmoOnMap > 0 ? "ranged, " + weapon.AmmoOnMap + " rounds of ammo for it on the map" : "ranged, no ammo for it on the map";
        }

        private static string WorkLine(IReadOnlyList<WorkPriorityReading> work)
        {
            var groups = new List<string>();
            for (int priority = 1; priority <= WorkRules.LowestPriority; priority++)
                AddGroup(groups, priority.ToString(), work.Where(each => !each.CannotDo && each.Priority == priority));
            AddGroup(groups, "off", work.Where(each => !each.CannotDo && each.Priority == 0));
            AddGroup(groups, "cannot do", work.Where(each => each.CannotDo));
            return groups.Count == 0 ? "none" : string.Join("; ", groups);
        }

        private static void AddGroup(List<string> groups, string name, IEnumerable<WorkPriorityReading> members)
        {
            List<string> names = members.Select(each => each.WorkType).ToList();
            if (names.Count > 0)
                groups.Add(name + " " + string.Join(", ", names));
        }
    }
}
