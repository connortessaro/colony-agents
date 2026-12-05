using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public partial class OverseerComponent
    {
        private readonly MessagesToOverseer messagesFromColonists = new MessagesToOverseer();

        internal ActionResult HearFromColonist(string colonist, TellOverseer message)
        {
            int tick = Find.TickManager.TicksGame;
            bool turnOwedBefore = messagesFromColonists.TurnOwed;
            ActionResult result = messagesFromColonists.Add(colonist, message.Text, message.Urgent, tick);
            if (result is Done)
                MindsComponent.WriteLog(MindLogLine.Message(tick, colonist, Name, SpeechRules.Cut(message.Text)));
            if (!turnOwedBefore && messagesFromColonists.TurnOwed)
                Log.Message("[ColonyAgents] Overseer wakes early: " + colonist + " sent something urgent");
            return result;
        }
    }
}
