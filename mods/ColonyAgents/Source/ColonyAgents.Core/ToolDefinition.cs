using System;
using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record ToolParameter(string Name, string Type, string Description, bool Required = true);

    public sealed record ToolDefinition(string Name, string Description, ToolParameter[] Parameters, Func<ToolArguments, MakeResult> Make)
    {
        public string TextHelp { get; init; } = "";

        public Func<string[], LineReading>? ReadLine { get; init; }

        public bool AsksAboutMe { get; init; }
    }

    public abstract record MakeResult;

    public sealed record Made(ColonistAction Action) : MakeResult;

    public sealed record WrongArguments(string Need) : MakeResult;

    public abstract record LineReading;

    public sealed record WordsByName(IReadOnlyDictionary<string, string> Values) : LineReading;

    public sealed record LineNotRead(string Error) : LineReading;

    public static class CellParameters
    {
        public static readonly ToolParameter X = new ToolParameter("x", "integer", "Cell x");
        public static readonly ToolParameter Z = new ToolParameter("z", "integer", "Cell z");
    }
}
