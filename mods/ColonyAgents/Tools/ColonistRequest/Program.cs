using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using ColonyAgents.Core;

if (args.Length != 2)
{
    Console.Error.WriteLine("usage: ColonistRequest <baseUrl> <model> < situations.json");
    return 2;
}
var settings = new ModelSettings(args[0].TrimEnd('/'), "", args[1]);
JsonArray situations = JsonNode.Parse(Console.In.ReadToEnd())?.AsArray() ?? throw new InvalidOperationException("stdin holds no JSON array of situations");
var requests = new JsonArray();
foreach (JsonNode? situation in situations)
{
    JsonNode given = situation ?? throw new InvalidOperationException("a situation is null");
    string perception = Text(given, "perception");
    MindMemory memory = MemoryFrom(given["memory"] ?? new JsonObject());
    string body = ChatRequest.Build(settings, PawnPrompt.ColonistSystem, PawnPrompt.UserMessage(perception, memory));
    requests.Add(JsonNode.Parse(body));
}
Console.Write(requests.ToJsonString());
return 0;

static string Text(JsonNode node, string key, string fallback = "")
{
    return node[key]?.GetValue<string>() ?? fallback;
}

static List<JsonNode> Items(JsonNode node, string key)
{
    return node[key]?.AsArray().Select(item => item ?? throw new InvalidOperationException(key + " holds a null")).ToList() ?? new List<JsonNode>();
}

static MindMemory MemoryFrom(JsonNode memory)
{
    return new MindMemory(
        Text(memory, "aboutMe"),
        Text(memory, "planNote"),
        Items(memory, "thoughts").Select(thought => thought.GetValue<string>()).ToList(),
        Items(memory, "failures").Select(failure => new RememberedFailure(Text(failure, "action"), Text(failure, "reason"), failure["count"]?.GetValue<int>() ?? 1, 0)).ToList(),
        Items(memory, "decisions").Select(DecisionFrom).ToList())
    {
        Heard = Items(memory, "heard").Select(word => new HeardWord(Text(word, "speaker"), Text(word, "text"))).ToList(),
        PlayerOrders = Items(memory, "playerOrders").Select(order => new PlayerOrderNote(0, Text(order, "description"), Text(order, "ending"))).ToList(),
        OthersProjects = Items(memory, "othersProjects").Select(project => new SharedProject(Text(project, "placer"), Text(project, "action"), project["hoursAgo"]?.GetValue<int>() ?? 0)).ToList(),
    };
}

static DecisionNote DecisionFrom(JsonNode decision)
{
    ActionResult result = decision["refused"] is JsonNode refused
        ? new Refused(refused.GetValue<string>())
        : new Done(Text(decision, "done"));
    return new DecisionNote(Text(decision, "action"), result, Text(decision, "ending"), decision["times"]?.GetValue<int>() ?? 1);
}
