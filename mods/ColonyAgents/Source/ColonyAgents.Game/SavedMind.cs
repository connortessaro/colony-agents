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
        public List<string>? Thoughts;
        public List<SavedDecision>? Decisions;

        public static SavedMind From(int pawnId, Mind mind)
        {
            return new SavedMind
            {
                PawnId = pawnId,
                Note = mind.PlanNote,
                AboutMe = mind.AboutMe,
                Thoughts = mind.Thoughts.All.ToList(),
                Decisions = mind.Recent.Notes.Select(SavedDecision.From).ToList(),
            };
        }

        public Mind ToMind()
        {
            var mind = new Mind();
            mind.PlanNote = PlanNote.Cut(Note ?? "");
            mind.AboutMe = IdentityText.Cut(AboutMe ?? "");
            if (Thoughts != null)
                mind.Thoughts.AddSaved(Thoughts.Where(thought => thought != null));
            if (Decisions != null)
                mind.Recent.AddSaved(Decisions.Where(decision => decision != null).Select(decision => decision.ToNote()));
            return mind;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref PawnId, "pawnId");
            Scribe_Values.Look(ref Note, "planNote", "");
            Scribe_Values.Look(ref AboutMe, "aboutMe", "");
            Scribe_Collections.Look(ref Thoughts, "thoughts", LookMode.Value);
            Scribe_Collections.Look(ref Decisions, "decisions", LookMode.Deep);
        }
    }

    public sealed class SavedDecision : IExposable
    {
        public string Action = "";
        public string Result = "";
        public string Ending = "";

        public static SavedDecision From(DecisionNote note)
        {
            return new SavedDecision { Action = note.Action, Result = note.Result, Ending = note.Ending };
        }

        public DecisionNote ToNote()
        {
            return new DecisionNote(Action ?? "", Result ?? "", Ending ?? "");
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref Action, "action", "");
            Scribe_Values.Look(ref Result, "result", "");
            Scribe_Values.Look(ref Ending, "ending", "");
        }
    }
}
