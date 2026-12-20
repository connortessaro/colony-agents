using System.Linq;
using ColonyAgents.Core;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public static class PlayerOrderWatcher
    {
        public static Job? Waiting(Pawn pawn, int? jobOrderedByMindId)
        {
            return pawn.jobs?.AllJobs().FirstOrDefault(job => job.playerForced && job.loadID != jobOrderedByMindId);
        }

        public static void NoteNewOrder(Pawn pawn, Mind mind)
        {
            Job? job = pawn.CurJob;
            JobDriver? driver = pawn.jobs?.curDriver;
            if (job == null || driver == null || !job.playerForced || job.loadID == mind.JobOrderedByMindId || mind.PlayerOrders.Knows(job.loadID))
                return;
            int jobId = job.loadID;
            string name = pawn.Name.ToStringShort;
            string description = Describe(job, driver);
            mind.PlayerOrders.Add(jobId, description);
            Log.Message("[ColonyAgents] " + name + " follows the player's order: " + description);
            driver.AddFinishAction(condition =>
            {
                string ending = JobEnding.Describe(condition.ToString());
                mind.PlayerOrders.End(jobId, ending);
                Log.Message("[ColonyAgents] " + name + "'s order from the player ended: " + description + ": " + ending);
            });
        }

        public static string Describe(Pawn pawn, Job job)
        {
            return pawn.CurJob == job && pawn.jobs.curDriver != null ? Describe(job, pawn.jobs.curDriver) : "an order waiting its turn: " + job.def.label;
        }

        private static string Describe(Job job, JobDriver driver)
        {
            string report = driver.GetReport().TrimEnd('.');
            if (report.Length > 0)
                report = char.ToLowerInvariant(report[0]) + report.Substring(1);
            return job.targetA.IsValid ? report + " at (" + job.targetA.Cell.x + "," + job.targetA.Cell.z + ")" : report;
        }
    }
}
