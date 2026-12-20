using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class AddBillToolTests
    {
        private static ColonistAction Parsed(string line)
        {
            bool ok = ActionText.TryParse(line, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return action!;
        }

        private static ColonistAction OrderMade(string arguments)
        {
            bool ok = ToolCallAction.TryMake(new ToolCall("add_bill", arguments), ToolSets.Pawn, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return action!;
        }

        private static string OrderError(string arguments)
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall("add_bill", arguments), ToolSets.Pawn, out _, out string error));
            return error;
        }

        [Fact]
        public void ABillNamesItsRecipeAndBenchAndMayKeepACountInStock()
        {
            Assert.Equal(new AddBill("cook simple meal", "fueled stove", 10), OrderMade("{\"recipe\":\"cook simple meal\",\"bench\":\"fueled stove\",\"keep\":10}"));
            Assert.Equal(new AddBill("make tribalwear", "crafting spot"), OrderMade("{\"recipe\":\"make tribalwear\",\"bench\":\"crafting spot\"}"));
        }

        [Fact]
        public void AKeepBelowOneIsRefusedBecauseLeavingKeepOutMakesItOnce()
        {
            Assert.Contains("keep", OrderError("{\"recipe\":\"cook simple meal\",\"bench\":\"fueled stove\",\"keep\":0}"));
            Assert.Contains("keep", OrderError("{\"recipe\":\"cook simple meal\",\"bench\":\"fueled stove\",\"keep\":-3}"));
        }

        [Fact]
        public void ABillWithoutARecipeOrABenchIsRefused()
        {
            Assert.Contains("bench", OrderError("{\"recipe\":\"cook simple meal\"}"));
            Assert.Contains("recipe", OrderError("{\"bench\":\"fueled stove\"}"));
        }

        [Fact]
        public void TheLineReadsTheLastAtAsTheBenchAndATrailingKeep()
        {
            Assert.Equal(new AddBill("cook simple meal", "fueled stove", 10), Parsed("add_bill cook simple meal at fueled stove keep 10"));
            Assert.Equal(new AddBill("make sculpture at home", "art bench"), Parsed("add_bill make sculpture at home at art bench"));
        }

        [Fact]
        public void TheLineOfABillParsesBackToTheSameBill()
        {
            var bills = new[] { new AddBill("cook simple meal", "fueled stove", 10), new AddBill("butcher creature", "butcher spot") };

            foreach (AddBill bill in bills)
                Assert.Equal(bill, Parsed(bill.Line));
        }

        [Fact]
        public void ALineWithoutABenchIsNotRead()
        {
            Assert.False(ActionText.TryParse("add_bill cook simple meal", out _, out string error));
            Assert.Contains("add_bill <recipe> at <bench>", error);
        }
    }
}
