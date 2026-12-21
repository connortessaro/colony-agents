using System.Collections.Generic;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ToolCallActionTests
    {
        private static ColonistAction Made(string name, string arguments)
        {
            return MadeFrom(name, arguments, ToolSets.Pawn);
        }

        private static ColonistAction MadeFrom(string name, string arguments, ToolSet offered)
        {
            bool ok = ToolCallAction.TryMake(new ToolCall(name, arguments), offered, out ColonistAction? action, out string error);
            Assert.True(ok, error);
            return action!;
        }

        private static string ErrorFor(string name, string arguments)
        {
            return ErrorFrom(name, arguments, ToolSets.Pawn);
        }

        private static string ErrorFrom(string name, string arguments, ToolSet offered)
        {
            bool ok = ToolCallAction.TryMake(new ToolCall(name, arguments), offered, out ColonistAction? action, out string error);
            Assert.False(ok);
            Assert.Null(action);
            return error;
        }

        private static string ErrorOrNothing(string name, ToolSet offered)
        {
            ToolCallAction.TryMake(new ToolCall(name, "{}"), offered, out ColonistAction? _, out string error);
            return error;
        }

        [Fact]
        public void NeedToolsMapToTheirActions()
        {
            Assert.Equal(new Eat(), Made("eat", "{}"));
            Assert.Equal(new Rest(), Made("rest", "{}"));
            Assert.Equal(new Flee(), Made("flee", "{}"));
            Assert.Equal(new KeepGoing(), Made("keep_going", "{}"));
        }

        [Fact]
        public void TextThatIsNotValidUnicodeIsRefusedNotThrown()
        {
            Assert.Equal("attack arguments hold text that is not valid", ErrorFor("attack", @"{""label"":""hare \ud800""}"));
        }

        [Fact]
        public void ThreatToolsMapToTheirActions()
        {
            Assert.Equal(new Undraft(), Made("undraft", "{}"));
            Assert.Equal(new Attack("Emu"), Made("attack", @"{""label"":""Emu""}"));
            Assert.Equal(new TakeShelter(), Made("take_shelter", "{}"));
            Assert.Equal("attack needs a label", ErrorFor("attack", "{}"));
        }

        [Fact]
        public void SayMapsToItsAction()
        {
            Assert.Equal(new Say("Anna", "chop the oak"), Made("say", @"{""to"":""Anna"",""text"":""chop the oak""}"));
            Assert.Equal("say needs to (a colonist name) and text", ErrorFor("say", @"{""to"":""Anna""}"));
            Assert.Equal("say needs to (a colonist name) and text", ErrorFor("say", @"{""text"":""hello""}"));
        }

        [Fact]
        public void EquipAndWearMapToTheirActions()
        {
            Assert.Equal(new Equip("Revolver"), Made("equip", @"{""label"":""Revolver""}"));
            Assert.Equal(new Wear("Parka"), Made("wear", @"{""label"":""Parka""}"));
            Assert.Equal("equip needs a label", ErrorFor("equip", "{}"));
            Assert.Equal("wear needs a label", ErrorFor("wear", "{}"));
        }

        [Fact]
        public void SetWorkPriorityMapsToItsActionWithAPriorityFromZeroToFour()
        {
            Assert.Equal(new SetWorkPriority("Cooking", 1), Made("set_work_priority", @"{""work"":""Cooking"",""priority"":1}"));
            Assert.Equal(new SetWorkPriority("Plant cutting", 0), Made("set_work_priority", @"{""work"":""Plant cutting"",""priority"":""0""}"));
            Assert.Contains("priority from 0 to 4", ErrorFor("set_work_priority", @"{""work"":""Cooking"",""priority"":5}"));
            Assert.Contains("priority from 0 to 4", ErrorFor("set_work_priority", @"{""work"":""Cooking"",""priority"":-1}"));
            Assert.Contains("needs work", ErrorFor("set_work_priority", @"{""priority"":1}"));
        }

        [Fact]
        public void EveryToolInTheToolListIsKnownToTheMapper()
        {
            foreach (string name in ToolSets.Pawn.Names)
                Assert.DoesNotContain("unknown tool", ErrorOrNothing(name, ToolSets.Pawn));
        }

        [Fact]
        public void EmptyArgumentsAreTreatedAsAnEmptyObject()
        {
            Assert.Equal(new Eat(), Made("eat", ""));
        }

        [Fact]
        public void NoteIsNoLongerATool()
        {
            Assert.StartsWith("unknown tool", ErrorFor("note", @"{""text"":""chop trees""}"));
        }

        [Fact]
        public void RidersDoNotChangeTheAction()
        {
            Assert.Equal(new Eat(), Made("eat", @"{""thought"":""I am hungry."",""plan"":""eat, then chop"",""about_me"":""I like food.""}"));
            Assert.Equal(new Attack("Emu"), Made("attack", @"{""thought"":""It bit me."",""label"":""Emu""}"));
        }

        [Fact]
        public void AMissingThoughtDoesNotRefuseTheAction()
        {
            Assert.Equal(new Eat(), Made("eat", "{}"));
            Assert.Equal(new Eat(), Made("eat", @"{""thought"":""""}"));
        }

        [Fact]
        public void ArgumentsThatAreNotJsonAreRefused()
        {
            Assert.Equal("attack arguments are not JSON", ErrorFor("attack", "label=Emu"));
        }

        [Fact]
        public void UnknownToolListsTheKnownOnes()
        {
            Assert.Equal("unknown tool \"dance\". Known: " + string.Join(", ", ToolSets.Pawn.Names), ErrorFor("dance", "{}"));
        }

    }
}
