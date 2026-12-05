using System;
using ColonyAgents.Core;

string baseUrl = args.Length > 0 ? args[0] : "";
var settings = new ModelSettings(baseUrl, "", "");
Console.Write(ChatRequest.BuildWithTools(settings, OverseerText.System, "", ToolSets.Overseer.Schema()));
