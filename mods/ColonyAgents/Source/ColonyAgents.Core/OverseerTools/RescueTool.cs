using System.Collections.Generic;

namespace ColonyAgents.Core
{
    public sealed record RescueColonist(string Patient, string Rescuer) : ColonistAction
    {
        public override string Line => "rescue " + Patient + (Rescuer.Length > 0 ? " " + Rescuer : "");
        public override bool StartsJob => false;
    }

    public static class RescueTool
    {
        private const string Help = "rescue needs the downed colonist and may name the rescuer: rescue <patient> [rescuer]";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "rescue",
            "Have a colonist carry a downed colonist to a free bed now, a medical bed first. Without a rescuer named, the nearest colonist who can carry them goes.",
            new[]
            {
                new ToolParameter("patient", "string", "The downed colonist's name"),
                new ToolParameter("rescuer", "string", "The rescuer's name; leave out for the nearest able colonist", Required: false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = words => ReadTwoNames(words, "patient", "rescuer", Help),
        };

        public static LineReading ReadTwoNames(string[] words, string first, string second, string help)
        {
            if (words.Length == 0 || words.Length > 2)
                return new LineNotRead(help);
            return new WordsByName(new Dictionary<string, string> { [first] = words[0], [second] = words.Length == 2 ? words[1] : "" });
        }

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("patient", out string patient))
                return new WrongArguments("needs patient, the downed colonist's name");
            arguments.TryText("rescuer", out string rescuer);
            return new Made(new RescueColonist(patient, rescuer));
        }
    }
}
