namespace ColonyAgents.Core
{
    public sealed record TendColonist(string Patient, string Doctor) : ColonistAction
    {
        public override string Line => "tend " + Patient + (Doctor.Length > 0 ? " " + Doctor : "");
        public override bool StartsJob => false;
    }

    public static class TendTool
    {
        private const string Help = "tend needs the patient and may name the doctor: tend <patient> [doctor]";

        public static readonly ToolDefinition Definition = new ToolDefinition(
            "tend",
            "Have a doctor tend a hurt or sick colonist now, where they lie, with the best medicine within reach. Tending stops bleeding. Without a doctor named, the colonist with the best Medicine skill who can do Doctor work goes.",
            new[]
            {
                new ToolParameter("patient", "string", "The patient's name"),
                new ToolParameter("doctor", "string", "The doctor's name; leave out for the best able doctor", Required: false),
            },
            Make)
        {
            TextHelp = Help,
            ReadLine = words => RescueTool.ReadTwoNames(words, "patient", "doctor", Help),
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryText("patient", out string patient))
                return new WrongArguments("needs patient, the colonist to tend");
            arguments.TryText("doctor", out string doctor);
            return new Made(new TendColonist(patient, doctor));
        }
    }
}
