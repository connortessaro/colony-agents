namespace ColonyAgents.Core
{
    public sealed record MarkMedicalBed(int CellX, int CellZ, bool Medical) : ColonistAction
    {
        public override string Line => "medical_bed " + CellX + " " + CellZ + " " + (Medical ? "yes" : "no");
        public override bool StartsJob => false;
    }

    public static class MedicalBedTool
    {
        public static readonly ToolDefinition Definition = new ToolDefinition(
            "medical_bed",
            "Mark the bed at cell x,z, as listed under Beds, as a medical bed or as an ordinary one. Downed, hurt and sick colonists are carried to medical beds and rest there; nobody owns a medical bed or sleeps in it.",
            new[]
            {
                CellParameters.X,
                CellParameters.Z,
                new ToolParameter("medical", "string", "yes to make it a medical bed, no to make it an ordinary bed"),
            },
            Make)
        {
            TextHelp = "medical_bed needs a cell and yes or no: medical_bed <x> <z> <yes|no>",
        };

        private static MakeResult Make(ToolArguments arguments)
        {
            if (!arguments.TryInt("x", out int x) || !arguments.TryInt("z", out int z) || !arguments.TryText("medical", out string answer) || !TryReadYesOrNo(answer, out bool medical))
                return new WrongArguments("needs integer x and z and medical as yes or no");
            return new Made(new MarkMedicalBed(x, z, medical));
        }

        private static bool TryReadYesOrNo(string answer, out bool yes)
        {
            string word = answer.ToLowerInvariant();
            yes = word == "yes" || word == "true";
            return yes || word == "no" || word == "false";
        }
    }
}
