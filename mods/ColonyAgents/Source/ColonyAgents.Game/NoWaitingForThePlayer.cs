using HarmonyLib;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class NoWaitingForThePlayer
    {
        public static bool MindsPlayInThisGame()
        {
            return Current.Game?.GetComponent<MindsComponent>()?.MindsPlay == true;
        }
    }

    [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.FinishProject))]
    public static class FinishedResearchArrivesAsALetter
    {
        public static void Prefix(ResearchProjectDef proj, ref bool doCompletionDialog)
        {
            if (!doCompletionDialog || !NoWaitingForThePlayer.MindsPlayInThisGame())
                return;
            doCompletionDialog = false;
            Find.LetterStack.ReceiveLetter("ResearchFinished".Translate(proj.LabelCap), proj.description, LetterDefOf.PositiveEvent);
        }
    }

    [HarmonyPatch(typeof(LetterStack), nameof(LetterStack.OpenAutomaticLetters))]
    public static class TimedLettersRunOutUnopened
    {
        public static bool Prefix()
        {
            return !NoWaitingForThePlayer.MindsPlayInThisGame();
        }
    }
}
