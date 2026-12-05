using System;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class CombatViewTests
    {
        private static readonly OverseenColonist Shad = new OverseenColonist("Shad", 30, "standing", 80, 60, 70)
        {
            X = 121,
            Z = 112,
            Drafted = true,
            Weapon = new HeldWeapon("assault rifle", IsRanged: true, HasAmmo: true),
            RoundsLeft = 34,
            HoursUntilBleedingOut = 5,
        };

        private static readonly OverseenColonist Anna = new OverseenColonist("Anna", 27, "lying down", 60, 50, 30)
        {
            X = 117,
            Z = 104,
            Weapon = new HeldWeapon("bolt-action rifle", IsRanged: true, HasAmmo: false),
            RoundsLeft = 0,
            Downed = true,
        };

        private static readonly OverseenColonist Stanley = new OverseenColonist("Stanley", 41, "hauling", 70, 70, 100)
        {
            X = 125,
            Z = 108,
            Weapon = new HeldWeapon("longsword", IsRanged: false, HasAmmo: false),
        };

        private static readonly OverseenHostile[] Raid =
        {
            new OverseenHostile("Pirate gunner", "assault rifle", 150, 150) { Group = "Iron Jackals" },
            new OverseenHostile("Pirate gunner", "assault rifle", 152, 151) { Group = "Iron Jackals" },
            new OverseenHostile("Pirate merc", "club", 130, 118) { Group = "Iron Jackals" },
            new OverseenHostile("Boar", "", 90, 110) { Group = "Boar" },
        };

        private static string Message(OverseenHostile[] hostiles, DefenseReading[]? defenses = null)
        {
            var facts = new OverseerFacts(new[] { Shad, Anna, Stanley }, new ColonyFacts(), 120, 110)
            {
                Hostiles = hostiles,
                Defenses = defenses ?? Array.Empty<DefenseReading>(),
            };
            return OverseerText.UserMessage(facts, new OverseerMemory("", Array.Empty<DecisionNote>()));
        }

        private static string LineWith(string message, string part)
        {
            return message.Split('\n').Single(line => line.Contains(part));
        }

        [Fact]
        public void EachHostileGroupShowsItsCountItsNearestCellAndItsDistance()
        {
            string message = Message(Raid);

            string jackals = LineWith(message, "Iron Jackals");
            Assert.Contains("3", jackals);
            Assert.Contains("(130,118)", jackals);
            Assert.Contains("13", jackals);
            Assert.Contains("assault rifle", jackals);
            Assert.Contains("club", jackals);
            string boars = LineWith(message, "Boar");
            Assert.Contains("1", boars);
            Assert.Contains("(90,110)", boars);
            Assert.Contains("30", boars);
        }

        [Fact]
        public void TheNearestGroupComesFirst()
        {
            string message = Message(Raid);

            Assert.True(message.IndexOf("Iron Jackals", StringComparison.Ordinal) < message.IndexOf("Boar", StringComparison.Ordinal));
        }

        [Fact]
        public void InAFightEachColonistShowsCellDraftAmmoAndWoundsThatMatter()
        {
            string message = Message(Raid);

            string shad = LineWith(message, "(121,112)");
            Assert.Contains("Shad", shad);
            Assert.Contains("drafted", shad);
            Assert.Contains("assault rifle", shad);
            Assert.Contains("ranged", shad);
            Assert.Contains("34", shad);
            Assert.Contains("70%", shad);
            Assert.Contains("5 hours", shad);
        }

        [Fact]
        public void InAFightAColonistWithAnEmptyGunIsShownAsNotShooting()
        {
            string anna = LineWith(Message(Raid), "(117,104)");

            Assert.Contains("Anna", anna);
            Assert.Contains("no ammo", anna);
            Assert.Contains("downed", anna);
            Assert.DoesNotContain("drafted", anna);
        }

        [Fact]
        public void InAFightEachColonistShowsTheDistanceToTheNearestHostile()
        {
            string stanley = LineWith(Message(Raid), "(125,108)");

            Assert.Contains("melee", stanley);
            Assert.Contains("11", stanley);
        }

        [Fact]
        public void InPeaceTheFightViewIsLeftOut()
        {
            string message = Message(Array.Empty<OverseenHostile>());

            Assert.DoesNotContain("(121,112)", message);
            Assert.DoesNotContain("34", message);
        }

        [Fact]
        public void DefensesAreListedInPeaceOrSayThereAreNone()
        {
            Assert.Contains("none", LineWith(Message(Array.Empty<OverseenHostile>()), "Defenses"));
        }

        [Fact]
        public void EachTurretShowsItsCellAndState()
        {
            string defenses = LineWith(Message(Array.Empty<OverseenHostile>(), new[]
            {
                new DefenseReading("mini-turret", 120, 130) { Turret = TurretState.Ready },
                new DefenseReading("mini-turret", 126, 130) { Turret = TurretState.NoPower },
                new DefenseReading("autocannon turret", 110, 130) { Turret = TurretState.NoAmmo },
            }), "Defenses");

            Assert.Contains("mini-turret at (120,130)", defenses);
            Assert.Contains("(126,130)", defenses);
            Assert.Contains("no power", defenses);
            Assert.Contains("(110,130)", defenses);
            Assert.Contains("no ammo", defenses);
        }

        [Fact]
        public void SandbagsAndBarricadesAreCountedWithTheAreaTheyCover()
        {
            string defenses = LineWith(Message(Array.Empty<OverseenHostile>(), new[]
            {
                new DefenseReading("sandbags", 110, 120),
                new DefenseReading("sandbags", 111, 120),
                new DefenseReading("sandbags", 112, 124),
                new DefenseReading("barricade", 100, 100),
            }), "Defenses");

            Assert.Contains("sandbags", defenses);
            Assert.Contains("3", defenses);
            Assert.Contains("(110,120)", defenses);
            Assert.Contains("(112,124)", defenses);
            Assert.Contains("barricade", defenses);
            Assert.Contains("(100,100)", defenses);
        }
    }
}
