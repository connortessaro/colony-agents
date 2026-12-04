using System.Linq;
using ColonyAgents.Core;
using UnityEngine;
using Verse;

namespace ColonyAgents.Game
{
    public class PerceptionHotkey : GameComponent
    {
        public PerceptionHotkey(Verse.Game game)
        {
        }

        public override void GameComponentOnGUI()
        {
            Event current = Event.current;
            if (current.type != EventType.KeyDown || !current.control || !current.shift || current.keyCode != KeyCode.M)
                return;
            current.Use();
            Pawn? pawn = PickColonist();
            if (pawn == null)
            {
                Log.Message("[ColonyAgents] no colonist to read");
                return;
            }
            Log.Message(PerceptionText.Format(ColonistReader.Read(pawn)));
        }

        private static Pawn? PickColonist()
        {
            if (Find.Selector.SingleSelectedThing is Pawn selected && selected.IsColonist)
                return selected;
            return Find.CurrentMap?.mapPawns.FreeColonists.FirstOrDefault();
        }
    }
}
