using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Xunit;

namespace ColonyAgents.Core.Tests
{
    public class ReplyTextPinTests
    {
        private static readonly OverseerFacts Facts = new OverseerFacts(new[] { new OverseenColonist("Anna", 27, "hauling steel", 64, 51, 100) }, new ColonyFacts(), 120, 110);

        private static List<DecisionNote> NotesForReply(IReadOnlyList<ToolCall> calls, ToolSet offered, Func<ColonistAction, ActionResult>? give)
        {
            var notes = new List<DecisionNote>();
            foreach (ToolCall call in calls.Take(8))
            {
                string actionText;
                string result;
                if (!ToolCallAction.TryMake(call, offered, out ColonistAction? action, out string toolError))
                {
                    actionText = call.Name + " " + call.ArgumentsJson;
                    result = "Refused: " + toolError;
                }
                else
                {
                    actionText = action.Line;
                    result = give == null
                        ? "Refused: there is no colony to order now"
                        : ActionText.FormatResult(give(action));
                }
                notes.Add(new DecisionNote(actionText, result));
            }
            return notes;
        }

        private static string LastOrdersSection(RecentDecisions orders)
        {
            string message = OverseerText.UserMessage(Facts, new OverseerMemory(orders.Notes));
            int start = message.IndexOf("My last orders", StringComparison.Ordinal);
            int end = message.IndexOf("\nGive your orders now", StringComparison.Ordinal);
            return message.Substring(start, end - start);
        }

        private static string LastDecisionsSection(RecentDecisions decisions)
        {
            var memory = new MindMemory("", "", Array.Empty<string>(), Array.Empty<RememberedFailure>(), decisions.Notes);
            string message = Prompts.UserMessage("PERCEPTION", memory);
            int start = message.IndexOf("My last decisions", StringComparison.Ordinal);
            int end = message.IndexOf("\nChoose one action", StringComparison.Ordinal);
            return message.Substring(start, end - start);
        }

        private static ActionResult Give(ColonistAction action)
        {
            return action switch
            {
                StartFarm => new Done("started the colony farm near (120,110)"),
                Wait => new Done("no new orders"),
                _ => new Refused("no hare is in reach"),
            };
        }

        [Fact]
        public void TheLastOrdersSectionReadsTheSameAsBefore()
        {
            ToolSet offered = ToolSets.ForOverseer(pawnMindsPlay: false);
            var orders = new RecentDecisions(16);
            orders.Add(new DecisionNote("stand_down (automatic: no hostile is left)", ActionText.FormatResult(new Done("nobody was drafted"))));
            var firstReply = new[]
            {
                new ToolCall("start_farm", @"{""thought"":""food first""}"),
                new ToolCall("dig", @"{""x"":1}"),
                new ToolCall("tell", @"{""thought"":""plan"",""to"":""all"",""text"":""hi""}"),
                new ToolCall("designate", @"{""thought"":""meat"",""work"":""hunt"",""label"":""Hare""}"),
                new ToolCall("designate", @"{""thought"":""meat"",""work"":""hunt"",""label"":""Hare""}"),
                new ToolCall("designate", @"{""thought"":""meat"",""work"":""hunt"",""label"":""Hare""}"),
            };
            foreach (DecisionNote note in NotesForReply(firstReply, offered, Give))
                orders.Add(note);
            foreach (DecisionNote note in NotesForReply(new[] { new ToolCall("wait", @"{""thought"":""nothing to do""}") }, offered, null))
                orders.Add(note);
            orders.Add(OverseerControl.DroppedReplyNote(OverseerControl.ControlChangedHands));

            Assert.Equal(
                "My last orders, oldest first:\n" +
                "  stand_down (automatic: no hostile is left): Done: nobody was drafted\n" +
                "  start_farm: Done: started the colony farm near (120,110)\n" +
                "  dig {\"x\":1}: Refused: unknown tool \"dig\". Known: zone, accept, stockpile_priority, shrink_zone, delete_zone, unforbid, start_farm, build, build_room, build_room_row, lay_floor, install, connect_power, designate, deconstruct, cancel, unmark, bill, set_work, medical_bed, prison_bed, capture, prisoner_interactio...\n" +
                "  tell {\"thought\":\"plan\",\"to\":\"all\",\"text\":\"hi\"}: Refused: unknown tool \"tell\". Known: zone, accept, stockpile_priority, shrink_zone, delete_zone, unforbid, start_farm, build, build_room, build_room_row, lay_floor, install, connect_power, designate, deconstruct, cancel, unmark, bill, set_work, medical_bed, prison_bed, capture, prisoner_interacti...\n" +
                "  designate hunt Hare x3: Refused: no hare is in reach\n" +
                "  wait: Refused: there is no colony to order now\n" +
                "  (a reply that arrived late): Refused: control changed hands while the model was thinking, so none of its orders were given\n",
                LastOrdersSection(orders));
        }

        [Fact]
        public void TheLastDecisionsSectionReadsTheSameAsBefore()
        {
            var decisions = new RecentDecisions();
            decisions.Add(new DecisionNote("fly", "Refused: unknown tool \"fly\". Known: eat, rest"));
            decisions.Add(new DecisionNote("eat", "Refused: the colonist is gone"));
            decisions.Add(new DecisionNote("rest", "Refused: the AI minds were turned off before this answer came back"));
            decisions.Add(new DecisionNote("goto 62 94", ActionText.FormatResult(new Done("walking to (62,94)")), JobEnding.StillRunning));
            decisions.Add(new DecisionNote("eat", ActionText.FormatResult(new Refused("you are not hungry: Food 91%"))));
            decisions.Add(new DecisionNote("eat", ActionText.FormatResult(new Refused("you are not hungry: Food 91%"))));

            Assert.Equal(
                "My last decisions, oldest first:\n" +
                "  fly: Refused: unknown tool \"fly\". Known: eat, rest\n" +
                "  eat: Refused: the colonist is gone\n" +
                "  rest: Refused: the AI minds were turned off before this answer came back\n" +
                "  goto 62 94: Done: walking to (62,94). Outcome: still running\n" +
                "  eat x2: Refused: you are not hungry: Food 91%\n",
                LastDecisionsSection(decisions));
        }
    }
}
