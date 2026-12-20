namespace ColonyAgents.Core
{
    public sealed record Tend(string Patient) : ColonistAction
    {
        public override string Line => "tend " + Patient;
        public override bool StartsJob => true;
    }

    public static class TendTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "tend",
            "Tend a colonist's wounds or illness where they lie, with the best medicine within reach. Tending stops bleeding and takes a while, so deal first with any hostile near you or the patient. Give your own name to tend yourself.",
            new[] { new ToolParameter("patient", "string", "The colonist's name, as written under Other colonists, or your own name") },
            Make)
        {
            TextHelp = "tend needs a colonist: tend <patient>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("patient", out string patient))
                return new WrongArguments("needs patient, the colonist to tend");
            return new Made(new Tend(patient));
        }
    }
}
