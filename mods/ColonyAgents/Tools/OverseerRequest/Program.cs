using System;
using ColonyAgents.Core;

string baseUrl = args.Length > 0 ? args[0] : "";
bool pawnMindsPlay = args.Length > 1 && args[1] == "pawn-minds-on";
var settings = new ModelSettings(baseUrl, "", "");
ToolSet tools = ToolSets.ForOverseer(pawnMindsPlay);
Console.Write(ChatRequest.BuildWithTools(settings, OverseerText.SystemFor(tools), "", tools.Schema()));
