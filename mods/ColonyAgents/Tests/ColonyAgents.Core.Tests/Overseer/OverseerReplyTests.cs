using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class OverseerReplyTests
    {
        private static readonly ToolSet Offered = ToolSets.ForOverseer(pawnMindsPlay: false);

        private static readonly ToolCall StartFarm = new ToolCall("start_farm", @"{""thought"":""food first""}");
        private static readonly ToolCall SetCooking = new ToolCall("set_work", @"{""thought"":""cook"",""colonist"":""Anna"",""type"":""Cooking"",""priority"":1}");

        [Fact]
        public void EachCallIsGivenInTheOrderItCameAndGetsOneRecord()
        {
            var given = new List<ColonistAction>();

            IReadOnlyList<OrderRecord> records = OverseerReply.Handle(new[] { StartFarm, SetCooking }, Offered, action =>
            {
                given.Add(action);
                return new Done("given " + given.Count);
            });

            Assert.IsType<StartFarm>(given[0]);
            Assert.Equal(new SetColonistWork("Anna", "Cooking", 1), given[1]);
            Assert.Equal(new[] { StartFarm, SetCooking }, records.Select(record => record.Call));
            Assert.Equal(given, records.Select(record => record.Action));
            Assert.Equal(new ActionResult[] { new Done("given 1"), new Done("given 2") }, records.Select(record => record.Result));
        }

        [Fact]
        public void EachRecordKeepsTheThoughtOfItsOwnCall()
        {
            var silentFarm = new ToolCall("start_farm", "{}");

            IReadOnlyList<OrderRecord> records = OverseerReply.Handle(new[] { StartFarm, silentFarm, SetCooking }, Offered, action => new Done(""));

            Assert.Equal(new[] { "food first", "", "cook" }, records.Select(record => record.Thought));
        }

        [Theory]
        [InlineData("dig", @"{""thought"":""rock"",""x"":1}")]
        [InlineData("tell", @"{""thought"":""plan"",""to"":""all"",""text"":""hi""}")]
        public void AToolThatWasNotOfferedIsRefusedAndNeverGiven(string name, string arguments)
        {
            int given = 0;

            OrderRecord record = Assert.Single(OverseerReply.Handle(new[] { new ToolCall(name, arguments) }, Offered, action =>
            {
                given++;
                return new Done("");
            }));

            Assert.Equal(0, given);
            Assert.Null(record.Action);
            Refused refused = Assert.IsType<Refused>(record.Result);
            Assert.Contains("\"" + name + "\"", refused.Reason);
            Assert.Equal(name + " " + arguments, record.ActionLine);
        }

        [Fact]
        public void ARefusalFromTheGameStaysARefusal()
        {
            OrderRecord record = Assert.Single(OverseerReply.Handle(new[] { StartFarm }, Offered, action => new Refused("no soil is free")));

            Assert.Equal(new Refused("no soil is free"), record.Result);
            Assert.Equal(new StartFarm().Line, record.ActionLine);
        }

        [Fact]
        public void TheNextPromptShowsEachRecordWithItsResult()
        {
            var hunt = new ToolCall("designate", @"{""thought"":""meat"",""work"":""hunt"",""label"":""Hare""}");
            ToolCall[] calls = { StartFarm, new ToolCall("dig", @"{""x"":1}"), hunt, hunt, hunt };
            IReadOnlyList<OrderRecord> records = OverseerReply.Handle(calls, Offered, action => action is StartFarm ? new Done("started the colony farm") : new Refused("no hare is in reach"));
            var orders = new RecentDecisions(16);
            foreach (OrderRecord record in records)
                orders.Add(new DecisionNote(record.ActionLine, record.Result));

            string message = OverseerText.UserMessage(new OverseerFacts(new OverseenColonist[0], new ColonyFacts(), 0, 0), new OverseerMemory(orders.Notes));

            string[] lines = message.Split('\n');
            Assert.Single(lines, line => line.Contains("start_farm") && line.Contains("Done") && line.Contains("started the colony farm"));
            Assert.Single(lines, line => line.Contains("dig") && line.Contains("Refused") && line.Contains("unknown tool"));
            Assert.Single(lines, line => line.Contains("designate hunt Hare x3") && line.Contains("Refused") && line.Contains("no hare is in reach"));
        }

        [Fact]
        public void CallsPastTheTurnLimitAreNotGiven()
        {
            int given = 0;
            ToolCall[] calls = Enumerable.Repeat(StartFarm, OverseerReply.MostOrdersPerTurn + 2).ToArray();

            IReadOnlyList<OrderRecord> records = OverseerReply.Handle(calls, Offered, action =>
            {
                given++;
                return new Done("");
            });

            Assert.Equal(8, given);
            Assert.Equal(8, records.Count);
        }
    }
}
