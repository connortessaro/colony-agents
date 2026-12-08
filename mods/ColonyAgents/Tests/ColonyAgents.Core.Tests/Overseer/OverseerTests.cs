using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class OverseerTests
    {
        private const string TwoCallsReply = @"{""choices"":[{""message"":{""role"":""assistant"",""reasoning_content"":""Plan."",""tool_calls"":[" +
            @"{""id"":""a"",""type"":""function"",""function"":{""name"":""start_farm"",""arguments"":""{\""thought\"":\""food\""}""}}," +
            @"{""id"":""b"",""type"":""function"",""function"":{""name"":""set_work"",""arguments"":""{\""thought\"":\""cook\"",\""colonist\"":\""Anna\"",\""type\"":\""Cooking\"",\""priority\"":1}""}}" +
            @"]}}],""usage"":{""prompt_tokens"":10,""completion_tokens"":5}}";

        private static OverseenColonist Anna => new OverseenColonist("Anna", 27, "hauling steel", FoodPercent: 64, MoodPercent: 51, HealthPercent: 100)
        {
            Traits = new[] { "Kind", "Optimist" },
            Skills = new[] { new SkillReading("Medical", 10, "major passion", false), new SkillReading("Plants", 0, "", false), new SkillReading("Shooting", 0, "", true) },
            Work = new[] { new WorkPriorityReading("Doctor", 1, false), new WorkPriorityReading("Growing", 0, false), new WorkPriorityReading("Hunting", 0, true) },
        };

        private static OverseerFacts Facts(double nutrition = 51.3, double nutritionPerDay = 5.6) => new OverseerFacts(new[] { Anna }, new ColonyFacts(), 120, 110)
        {
            FoodNutrition = nutrition,
            FoodNutritionPerDay = nutritionPerDay,
            Soil = new[] { new SoilPatch(122, 114, 133, 125, 144, 10) },
        };

        private static string Message(OverseerFacts facts) => OverseerText.UserMessage(facts, new OverseerMemory(Array.Empty<DecisionNote>()));

        [Fact]
        public void EveryToolCallInAReplyIsKeptInOrder()
        {
            ChoseTool chose = Assert.IsType<ChoseTool>(ModelReplyParser.Parse(TwoCallsReply));

            Assert.Equal(new[] { "start_farm", "set_work" }, chose.Calls.Select(call => call.Name));
        }

        [Fact]
        public void SetWorkNamesAColonistAWorkTypeAndAPriority()
        {
            ToolSet overseerTools = ToolSets.Overseer;
            Assert.True(ToolCallAction.TryMake(new ToolCall("set_work", @"{""colonist"":""Anna"",""type"":""Cooking"",""priority"":1}"), overseerTools, out ColonistAction? action, out _));
            Assert.Equal(new SetColonistWork("Anna", "Cooking", 1), action);
            Assert.False(ToolCallAction.TryMake(new ToolCall("set_work", @"{""colonist"":""Anna"",""type"":""Cooking"",""priority"":7}"), overseerTools, out _, out string error));
            Assert.Equal("set_work needs a colonist, a type and an integer priority from 0 to 4", error);
            Assert.True(ToolCallAction.TryMake(new ToolCall("wait", "{}"), overseerTools, out ColonistAction? wait, out _));
            Assert.Equal(new Wait(), wait);
        }

        [Fact]
        public void TheOverseerGetsColonyToolsAndNoPersonalOnes()
        {
            Assert.Empty(ToolSets.Overseer.Names.Intersect(ToolSets.Pawn.Names));
            using JsonDocument tools = JsonDocument.Parse(ToolSets.Overseer.Schema().ToJsonString());
            foreach (JsonElement tool in tools.RootElement.EnumerateArray())
            {
                JsonElement parameters = tool.GetProperty("function").GetProperty("parameters");
                Assert.Contains("thought", parameters.GetProperty("required").EnumerateArray().Select(name => name.GetString()));
                Assert.False(parameters.GetProperty("properties").TryGetProperty("about_me", out _));
            }
        }

        [Fact]
        public void TheOverseersBillAlwaysSaysHowManyToKeep()
        {
            using JsonDocument tools = JsonDocument.Parse(ToolSets.Overseer.Schema().ToJsonString());
            JsonElement bill = tools.RootElement.EnumerateArray().Single(tool => tool.GetProperty("function").GetProperty("name").GetString() == "bill");

            Assert.Contains("keep", bill.GetProperty("function").GetProperty("parameters").GetProperty("required").EnumerateArray().Select(name => name.GetString()));
        }

        [Fact]
        public void TheMessageShowsEachColonistsSkillsAndWork()
        {
            string message = Message(Facts());

            Assert.Contains("Anna, 27. Traits: Kind, Optimist. Now: hauling steel. Food 64%, mood 51%, health 100%.", message);
            Assert.Contains("Skills: Medical 10 (major passion), Plants 0; cannot do: Shooting", message);
            Assert.Contains("Work: 1 Doctor; off Growing; cannot do Hunting", message);
        }

        [Fact]
        public void TheMessageSaysHowManyDaysTheFoodLasts()
        {
            Assert.Contains("Food: about 9 days left for 1 colonist", Message(Facts(51.3, 5.6)));
            Assert.Contains("Food: none left for 1 colonist", Message(Facts(0, 5.6)));
            Assert.Contains("Food: less than 1 day left for 1 colonist", Message(Facts(2, 5.6)));
        }

        [Fact]
        public void TheDaysOfFoodLeaveOutForbiddenFoodAndTheMessageCountsItApart()
        {
            string message = Message(Facts(11.2, 5.6) with { ForbiddenFoodNutrition = 28 });

            Assert.Contains("about 2 days left for 1 colonist", message);
            Assert.Contains("about 5 days", message);
            Assert.Contains("unforbid", message);
        }

        [Fact]
        public void TheMessageSaysWhetherTheColonyHasARoofedRoom()
        {
            Assert.Contains("no roofed room", Message(Facts()));
            string sheltered = Message(Facts() with { EnclosedRooms = new[] { new RoomReading(9, 9, 11, 21, 13, 23) } });
            Assert.DoesNotContain("no roofed room", sheltered);
            Assert.Contains("9 cells", sheltered);
        }

        [Fact]
        public void TheMessageListsFertileSoilAndEndsAskingForOrders()
        {
            string message = Message(Facts());

            Assert.Contains("(122,114) to (133,125), 144 cells, 10 cells from the colony center", message);
            Assert.EndsWith("Give your orders now by calling tools. Call several tools at once to give several orders.", message);
        }

        [Fact]
        public void ArmNamesAColonistAndAWeapon()
        {
            ToolSet overseerTools = ToolSets.Overseer;
            Assert.True(ToolCallAction.TryMake(new ToolCall("arm", @"{""colonist"":""Stanley"",""weapon"":""Ruger Redhawk""}"), overseerTools, out ColonistAction? action, out _));
            Assert.Equal(new ArmColonist("Stanley", "Ruger Redhawk"), action);
            Assert.False(ToolCallAction.TryMake(new ToolCall("arm", @"{""colonist"":""Stanley""}"), overseerTools, out _, out string error));
            Assert.Contains("weapon", error);
        }

        [Fact]
        public void TheMessageShowsTheWeaponEachColonistHoldsOrThatTheyHoldNone()
        {
            OverseenColonist stanley = Anna with { Name = "Stanley", Weapon = new HeldWeapon("Ruger Redhawk", IsRanged: true, HasAmmo: false) };
            OverseenColonist shad = Anna with { Name = "Shad", Weapon = null };

            string withGun = Message(Facts() with { Colonists = new[] { stanley } });
            string unarmed = Message(Facts() with { Colonists = new[] { shad } });

            Assert.Contains("Ruger Redhawk", withGun);
            Assert.Contains("no ammo", withGun);
            Assert.Contains("no weapon", unarmed);
        }

        [Fact]
        public void TheMessageShowsWhetherEachColonistCanFight()
        {
            string fighter = Message(Facts() with { Colonists = new[] { Anna } });
            string peaceful = Message(Facts() with { Colonists = new[] { Anna with { CanDoViolence = false, CanShoot = false } } });
            string meleeOnly = Message(Facts() with { Colonists = new[] { Anna with { CanShoot = false } } });

            Assert.DoesNotContain("violence", fighter);
            Assert.Contains("violence", peaceful);
            Assert.Contains("melee only", meleeOnly);
        }

        [Fact]
        public void TheMessageListsLooseWeaponsWithTheirCellsAndAmmoOnTheMap()
        {
            var weapons = new[]
            {
                new LooseWeapon("Ruger Redhawk", 60, 95, IsRanged: true) { NeedsAmmo = true, AmmoOnMap = 40 },
                new LooseWeapon("bolt-action rifle", 70, 90, IsRanged: true) { NeedsAmmo = true, AmmoOnMap = 0 },
                new LooseWeapon("plasteel knife", 61, 96, IsRanged: false),
            };

            string message = Message(Facts() with { Weapons = weapons });

            Assert.Contains("Ruger Redhawk at (60,95)", message);
            Assert.Contains("40", message);
            Assert.Contains("bolt-action rifle at (70,90)", message);
            Assert.Contains("plasteel knife at (61,96)", message);
            string rifleLine = message.Split('\n').Single(line => line.Contains("bolt-action rifle"));
            Assert.Contains("no ammo", rifleLine);
            string knifeLine = message.Split('\n').Single(line => line.Contains("plasteel knife"));
            Assert.DoesNotContain("ammo", knifeLine);
        }

        [Fact]
        public void ManyLooseWeaponsAreCutAndTheRestCounted()
        {
            LooseWeapon[] weapons = Enumerable.Range(0, OverseerText.MostWeaponsShown + 2)
                .Select(index => new LooseWeapon("club " + index, index, 5, IsRanged: false))
                .ToArray();

            string message = Message(Facts() with { Weapons = weapons });

            Assert.Contains("club 0 at (0,5)", message);
            Assert.DoesNotContain("club " + (OverseerText.MostWeaponsShown + 1) + " at", message);
            Assert.Contains("2 more", message);
        }

        [Fact]
        public void TheMessageListsWhatTheColonyCanBuildAndItsStuff()
        {
            var bed = new Buildable("bed", "furniture", 45, Array.Empty<MaterialAmount>(), "wood",
                new[] { new MaterialChoice("wood", true, new[] { new MaterialCount("wood", 45, 300) }) });

            string message = Message(Facts() with { CanBuild = new[] { bed }, StuffOnMap = new[] { new MaterialAmount("wood", 300) } });

            Assert.Contains("bed 45", message);
            Assert.Contains("wood 300", message);
        }

        [Fact]
        public void TheMessageCarriesTheLastOrders()
        {
            string message = OverseerText.UserMessage(Facts(), new OverseerMemory(new[] { new DecisionNote("start_farm", new Done("started the colony farm")) }));

            Assert.Contains("My last orders, oldest first:\n  start_farm: Done: started the colony farm", message);
        }

        [Fact]
        public void WithoutAIMindsTheOverseerIsNotOfferedTell()
        {
            ToolSet tools = ToolSets.ForOverseer(pawnMindsPlay: false);

            Assert.DoesNotContain("tell", tools.Names);
            Assert.False(ToolCallAction.TryMake(new ToolCall("tell", @"{""thought"":""plan"",""to"":""all"",""text"":""we build a freezer""}"), tools, out _, out _));
            Assert.DoesNotContain(MessagesToOverseer.Header.TrimEnd(':'), OverseerText.SystemFor(tools));
        }

        [Fact]
        public void WithAIMindsTheOverseerKeepsEveryTool()
        {
            Assert.Equal(ToolSets.Overseer.Names, ToolSets.ForOverseer(pawnMindsPlay: true).Names);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void EveryToolTheSystemTextNamesIsOffered(bool pawnMindsPlay)
        {
            ToolSet offered = ToolSets.ForOverseer(pawnMindsPlay);
            string[] words = Regex.Split(OverseerText.SystemFor(offered), "[^A-Za-z_]+");

            IEnumerable<string> named = ToolSets.Overseer.Names.Where(words.Contains);

            Assert.All(named, name => Assert.Contains(name, offered.Names));
        }

        [Fact]
        public void OrdersRestoredFromASaveReachThePromptOldestFirstWithTheirCounts()
        {
            var restored = new RecentDecisions(16);
            restored.AddSaved(new[]
            {
                new DecisionNote("start_farm", new Done("started the colony farm")),
                new DecisionNote("hunt Hare", new Refused("no hare is in reach"), Times: 3),
            });

            string message = OverseerText.UserMessage(Facts(), new OverseerMemory(restored.Notes));

            int farm = message.IndexOf("start_farm: Done", StringComparison.Ordinal);
            int hunt = message.IndexOf("hunt Hare x3: Refused", StringComparison.Ordinal);
            Assert.True(farm >= 0 && hunt > farm);
        }
    }
}
