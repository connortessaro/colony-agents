using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public sealed class SavedMind : IExposable
    {
        public int PawnId;
        public string Note = "";
        public string AboutMe = "";
        public bool FirstSettingsApplied;
        public int JobOrderedByMindId = NoJob;
        public List<string>? Thoughts;
        public List<SavedFailure>? Failures;
        public List<SavedDecision>? Decisions;
        public List<SavedPlayerOrder>? PlayerOrders;
        public List<SavedShownDecision>? Shown;

        private const int NoJob = -1;

        public static SavedMind From(int pawnId, Mind mind)
        {
            return new SavedMind
            {
                PawnId = pawnId,
                Note = mind.PlanNote,
                AboutMe = mind.AboutMe,
                FirstSettingsApplied = mind.FirstSettingsApplied,
                JobOrderedByMindId = mind.JobOrderedByMindId ?? NoJob,
                Thoughts = mind.Thoughts.All.ToList(),
                Failures = mind.Failures.All.Select(SavedFailure.From).ToList(),
                Decisions = mind.Recent.Notes.Select(SavedDecision.From).ToList(),
                PlayerOrders = mind.PlayerOrders.Notes.Select(SavedPlayerOrder.From).ToList(),
                Shown = mind.Shown.OldestFirst.Select(SavedShownDecision.From).ToList(),
            };
        }

        public Mind ToMind()
        {
            var mind = new Mind();
            mind.PlanNote = PlanNote.Cut(Note ?? "");
            mind.AboutMe = IdentityText.Cut(AboutMe ?? "");
            mind.FirstSettingsApplied = FirstSettingsApplied;
            mind.JobOrderedByMindId = JobOrderedByMindId == NoJob ? null : JobOrderedByMindId;
            if (Thoughts != null)
                mind.Thoughts.AddSaved(Thoughts.Where(thought => thought != null));
            if (Failures != null)
                mind.Failures.AddSaved(Failures.Where(failure => failure != null).Select(failure => failure.ToFailure()));
            if (Decisions != null)
                mind.Recent.AddSaved(Decisions.Where(decision => decision != null).Select(decision => decision.ToNote()));
            if (PlayerOrders != null)
                mind.PlayerOrders.AddSaved(PlayerOrders.Where(order => order != null).Select(order => order.ToNote()));
            if (Shown != null)
                mind.Shown.AddSaved(Shown.Where(decision => decision != null).Select(decision => decision.ToShown()));
            return mind;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref PawnId, "pawnId");
            Scribe_Values.Look(ref Note, "planNote", "");
            Scribe_Values.Look(ref AboutMe, "aboutMe", "");
            Scribe_Values.Look(ref FirstSettingsApplied, "firstSettingsApplied", false);
            Scribe_Values.Look(ref JobOrderedByMindId, "jobOrderedByMindId", NoJob);
            Scribe_Collections.Look(ref Thoughts, "thoughts", LookMode.Value);
            Scribe_Collections.Look(ref Failures, "failures", LookMode.Deep);
            Scribe_Collections.Look(ref Decisions, "decisions", LookMode.Deep);
            Scribe_Collections.Look(ref PlayerOrders, "playerOrders", LookMode.Deep);
            Scribe_Collections.Look(ref Shown, "shownDecisions", LookMode.Deep);
        }
    }

    public sealed class SavedShownDecision : IExposable
    {
        public int Tick;
        public string Action = "";
        public string Result = "";
        public string Thought = "";
        public string Ending = "";

        public static SavedShownDecision From(ShownDecision shown)
        {
            return new SavedShownDecision { Tick = shown.Tick, Action = shown.Action, Result = shown.Result, Thought = shown.Thought, Ending = shown.Ending };
        }

        public ShownDecision ToShown()
        {
            return new ShownDecision(Tick, Action ?? "", Result ?? "", Thought ?? "", Ending ?? "");
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref Tick, "tick");
            Scribe_Values.Look(ref Action, "action", "");
            Scribe_Values.Look(ref Result, "result", "");
            Scribe_Values.Look(ref Thought, "thought", "");
            Scribe_Values.Look(ref Ending, "ending", "");
        }
    }

    public sealed class SavedPlayerOrder : IExposable
    {
        public int JobId;
        public string Description = "";
        public string Ending = "";

        public static SavedPlayerOrder From(PlayerOrderNote note)
        {
            return new SavedPlayerOrder { JobId = note.JobId, Description = note.Description, Ending = note.Ending };
        }

        public PlayerOrderNote ToNote()
        {
            return new PlayerOrderNote(JobId, Description ?? "", Ending ?? "");
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref JobId, "jobId");
            Scribe_Values.Look(ref Description, "description", "");
            Scribe_Values.Look(ref Ending, "ending", "");
        }
    }

    public sealed class SavedDecision : IExposable
    {
        public string Action = "";
        public string Result = "";
        public string Ending = "";
        public int Times = 1;

        public static SavedDecision From(DecisionNote note)
        {
            return new SavedDecision { Action = note.Action, Result = ActionText.FormatResult(note.Result), Ending = note.Ending, Times = note.Times };
        }

        public DecisionNote ToNote()
        {
            return new DecisionNote(Action ?? "", ActionText.ParseResult(Result ?? ""), Ending ?? "", Times);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref Action, "action", "");
            Scribe_Values.Look(ref Result, "result", "");
            Scribe_Values.Look(ref Ending, "ending", "");
            Scribe_Values.Look(ref Times, "times", 1);
        }
    }

    public sealed class SavedFailure : IExposable
    {
        public string Action = "";
        public string Reason = "";
        public int Count = 1;
        public int LastTick;

        public static SavedFailure From(RememberedFailure failure)
        {
            return new SavedFailure { Action = failure.Action, Reason = failure.Reason, Count = failure.Count, LastTick = failure.LastTick };
        }

        public RememberedFailure ToFailure()
        {
            return new RememberedFailure(Action ?? "", Reason ?? "", Count, LastTick);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref Action, "action", "");
            Scribe_Values.Look(ref Reason, "reason", "");
            Scribe_Values.Look(ref Count, "count", 1);
            Scribe_Values.Look(ref LastTick, "lastTick");
        }
    }
}
