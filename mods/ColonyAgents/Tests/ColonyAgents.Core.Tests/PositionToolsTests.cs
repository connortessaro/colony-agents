using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class PositionToolsTests
    {
        private static ColonistAction Made(string tool, string arguments)
        {
            bool ok = ToolCallAction.TryMake(new ToolCall(tool, arguments), ToolSets.Pawn, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return action!;
        }

        private static string MakeError(string tool, string arguments)
        {
            Assert.False(ToolCallAction.TryMake(new ToolCall(tool, arguments), ToolSets.Pawn, out _, out string error));
            return error;
        }

        private static ColonistAction Parsed(string line)
        {
            bool ok = ActionText.TryParse(line, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return action!;
        }

        [Fact]
        public void BothNameACellStartAJobAndDraftTheColonist()
        {
            ColonistAction cover = Made("take_cover_at", "{\"x\":122,\"z\":130}");
            ColonistAction retreat = Made("retreat_to", "{\"x\":114,\"z\":126}");

            Assert.Equal(new TakeCoverAt(122, 130), cover);
            Assert.Equal(new RetreatTo(114, 126), retreat);
            Assert.True(cover.StartsJob && cover.Drafts);
            Assert.True(retreat.StartsJob && retreat.Drafts);
        }

        [Fact]
        public void OnlyFightingActionsDraftTheColonist()
        {
            Assert.True(new Attack("Kofi").Drafts);
            Assert.False(new Rescue("Bo").Drafts);
            Assert.False(new Eat().Drafts);
            Assert.False(new KeepGoing().Drafts);
        }

        [Fact]
        public void ACellNeedsWholeNumbers()
        {
            Assert.Contains("x and z", MakeError("take_cover_at", "{\"x\":122}"));
            Assert.Contains("x and z", MakeError("retreat_to", "{\"x\":\"west\",\"z\":3}"));
        }

        [Fact]
        public void TheLineOfEachParsesBackToTheSameAction()
        {
            foreach (ColonistAction action in new ColonistAction[] { new TakeCoverAt(122, 130), new RetreatTo(0, 249) })
                Assert.Equal(action, Parsed(action.Line));
        }
    }
}
