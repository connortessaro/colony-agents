using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public partial class OverseerComponent
    {
        internal ActionResult HearFromColonist(string colonist, TellOverseer message)
        {
            int tick = Find.TickManager.TicksGame;
            bool turnOwedBefore = wakes.Messages.OwedTurn.IsOwed;
            ActionResult result = wakes.Messages.Add(colonist, message.Text, message.Urgent, tick);
            if (result is Done)
                MindsComponent.WriteLog(MindLogLine.Message(tick, colonist, Name, SpeechRules.Cut(message.Text)));
            if (!turnOwedBefore && wakes.Messages.OwedTurn.IsOwed)
                Log.Message("[ColonyAgents] Overseer wakes early: " + colonist + " sent something urgent");
            return result;
        }
    }
}
