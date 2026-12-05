namespace ColonyAgents.Core
{
    public sealed record DecisionNote(string Action, ActionResult Result, string Ending = "", int Times = 1);
}
