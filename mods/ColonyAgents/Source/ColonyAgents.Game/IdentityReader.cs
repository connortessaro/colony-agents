using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class IdentityReader
    {
        public static string SeedAboutMe(Pawn pawn)
        {
            var backstories = new List<StoryLine>();
            if (pawn.story?.Childhood != null)
                backstories.Add(Story(pawn, pawn.story.Childhood));
            if (pawn.story?.Adulthood != null)
                backstories.Add(Story(pawn, pawn.story.Adulthood));
            IReadOnlyList<StoryLine> traits = pawn.story == null
                ? new List<StoryLine>()
                : pawn.story.traits.allTraits.Select(trait => new StoryLine(trait.LabelCap.ToString(), Resolved(pawn, trait.CurrentData.description))).ToList();
            return IdentityText.Seed(backstories, traits);
        }

        private static StoryLine Story(Pawn pawn, BackstoryDef backstory)
        {
            return new StoryLine(backstory.TitleCapFor(pawn.gender), Resolved(pawn, backstory.description));
        }

        private static string Resolved(Pawn pawn, string? description)
        {
            if (description.NullOrEmpty())
                return "";
            return description.Formatted(pawn.Named("PAWN")).AdjustedFor(pawn).Resolve().StripTags();
        }
    }
}
