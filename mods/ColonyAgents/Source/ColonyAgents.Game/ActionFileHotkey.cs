using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ColonyAgents.Core;
using UnityEngine;
using Verse;

namespace ColonyAgents.Game
{
    public class ActionFileHotkey : GameComponent
    {
        public ActionFileHotkey(Verse.Game game)
        {
        }

        public static string ActionFilePath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "colony-agents-action.txt");
        }

        private bool runRequested;

        public override void GameComponentOnGUI()
        {
            Event current = Event.current;
            if (current.type != EventType.KeyDown || !current.control || !current.shift || current.keyCode != KeyCode.H)
                return;
            current.Use();
            runRequested = true;
        }

        public override void GameComponentUpdate()
        {
            if (!runRequested)
                return;
            runRequested = false;
            string line = ReadActionLine();
            if (!ActionText.TryParse(line, out ColonistAction? action, out string error))
            {
                Log.Message("[ColonyAgents] action: cannot read \"" + line + "\": " + error);
                return;
            }
            string verb = line.Trim().Split(' ')[0].ToLowerInvariant();
            if (ToolSets.Overseer.Names.Contains(verb))
                OrderForTheColony(line, action);
            else
                OfferToAColonist(line, action);
        }

        private static void OrderForTheColony(string line, ColonistAction action)
        {
            Map? map = Find.AnyPlayerHomeMap;
            List<Pawn> colonists = map?.mapPawns.FreeColonistsSpawned.ToList() ?? new List<Pawn>();
            if (map == null || colonists.Count == 0)
            {
                Log.Message("[ColonyAgents] action: no colony to order");
                return;
            }
            Log.Message("[ColonyAgents] action: " + OverseerComponent.Name + " \"" + line + "\" -> " + ActionText.FormatResult(Current.Game.GetComponent<OverseerComponent>().GiveOrder(map, colonists, action)));
        }

        private static void OfferToAColonist(string line, ColonistAction action)
        {
            Pawn? pawn = ColonistPicker.Pick();
            if (pawn == null)
            {
                Log.Message("[ColonyAgents] action: no colonist to act");
                return;
            }
            Log.Message("[ColonyAgents] action: " + pawn.Name.ToStringShort + " \"" + line + "\" -> " + ActionText.FormatResult(Current.Game.GetComponent<MindsComponent>().Offer(pawn, action)));
        }

        private static string ReadActionLine()
        {
            if (!File.Exists(ActionFilePath()))
                return "";
            return File.ReadAllLines(ActionFilePath()).FirstOrDefault(line => line.Trim().Length > 0) ?? "";
        }
    }
}
