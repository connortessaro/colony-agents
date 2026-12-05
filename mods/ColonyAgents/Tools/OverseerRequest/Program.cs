using System;
using ColonyAgents.Core;

string baseUrl = args.Length > 0 ? args[0] : "";
bool pawnMindsPlay = args.Length > 1 && args[1] == "pawn-minds-on";
var settings = new ModelSettings(baseUrl, "", "");
Console.Write(ChatRequest.BuildWithTools(settings, OverseerText.SystemFor(pawnMindsPlay), "", ToolSets.ForOverseer(pawnMindsPlay).Schema()));
