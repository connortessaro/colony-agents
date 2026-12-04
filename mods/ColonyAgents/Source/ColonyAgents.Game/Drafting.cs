using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public static class Drafting
    {
        public static ActionResult Draft(Pawn pawn)
        {
            if (Hands.CannotActNow(pawn) is JobRefused cannotAct)
                return new Refused(cannotAct.Reason);
            string? refusal = FightRules.DraftRefusal(pawn.Drafted, pawn.drafter != null && pawn.drafter.ShowDraftGizmo);
            if (refusal != null)
                return new Refused(refusal);
            pawn.drafter!.Drafted = true;
            return new Done("drafted: you stand still unless you choose an action");
        }

        public static ActionResult Undraft(Pawn pawn)
        {
            if (Hands.CannotActNow(pawn) is JobRefused cannotAct)
                return new Refused(cannotAct.Reason);
            string? refusal = FightRules.UndraftRefusal(pawn.Drafted);
            if (refusal != null)
                return new Refused(refusal);
            pawn.drafter.Drafted = false;
            return new Done("undrafted: your normal routine takes over again");
        }
    }
}
