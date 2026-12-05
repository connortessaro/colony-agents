using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Bills
    {
        public static ActionResult Queue(Pawn pawn, QueueBill order)
        {
            if (Hands.CannotActNow(pawn) is JobRefused cannotAct)
                return new Refused(cannotAct.Reason);
            List<Building_WorkTable> benches = BenchesNearestFirst(pawn.Map, pawn.Position);
            if (benches.Count == 0)
                return new Refused(BillRules.NoBench);

            List<string> benchLabels = benches.Select(BenchLabel).Distinct().ToList();
            IReadOnlyList<string> benchMatches = NameMatching.Matching(order.Bench, benchLabels);
            if (benchMatches.Count == 0)
                return new Refused(BillRules.NoSuchBench(order.Bench, benchLabels));
            if (benchMatches.Count > 1)
                return new Refused(BillRules.SeveralBenches(order.Bench, benchMatches));
            Building_WorkTable bench = benches.First(each => BenchLabel(each) == benchMatches[0]);
            string benchLabel = benchMatches[0];

            List<RecipeDef> recipes = bench.def.AllRecipes;
            IReadOnlyList<string> recipeMatches = NameMatching.Matching(order.Recipe, recipes.Select(RecipeLabel).ToList());
            if (recipeMatches.Count == 0)
                return new Refused(BillRules.NoSuchRecipe(order.Recipe, benchLabel, OfferedRecipes(bench)));
            if (recipeMatches.Count > 1)
                return new Refused(BillRules.SeveralRecipes(order.Recipe, benchLabel, recipeMatches));
            RecipeDef chosen = recipes.First(recipe => RecipeLabel(recipe) == recipeMatches[0]);

            Bill_Production? existing = order.Keep > 0
                ? bench.BillStack.Bills.OfType<Bill_Production>().FirstOrDefault(each => each.recipe == chosen)
                : null;
            Bill bill = (Bill?)existing ?? chosen.MakeNewBill();
            var production = bill as Bill_Production;
            bool countsProduct = production != null && chosen.WorkerCounter.CanCountProducts(production);

            WorkTypeDef? workType = WorkTypeFor(bench, chosen);
            List<Pawn> able = pawn.Map.mapPawns.FreeColonistsSpawned.Where(each => workType == null || !each.WorkTypeIsDisabled(workType)).ToList();
            bool someoneHasTheSkill = able.Any(each => chosen.FirstSkillRequirementPawnDoesntSatisfy(each) == null);
            SkillRequirement? skillShort = someoneHasTheSkill || able.Count == 0 ? null : chosen.FirstSkillRequirementPawnDoesntSatisfy(able[0]);
            var facts = new BillFacts(
                Recipe: RecipeLabel(chosen),
                Bench: benchLabel,
                BenchX: bench.Position.x,
                BenchZ: bench.Position.z,
                Unlocked: IsOffered(bench, chosen),
                NeedsResearch: ResearchStillNeeded(chosen),
                BillsOnBench: bench.BillStack.Count,
                WorkType: workType?.defName ?? "",
                NobodyCanDoWork: workType != null && able.Count == 0,
                NobodyHasWorkOn: workType != null && !able.Any(each => each.workSettings?.WorkIsActive(workType) ?? false),
                Skill: skillShort?.skill.LabelCap.ToString() ?? "",
                SkillNeeded: skillShort?.minLevel ?? 0,
                BestSkillLevel: skillShort == null ? 0 : able.Max(each => each.skills?.GetSkill(skillShort.skill)?.Level ?? 0),
                MissingIngredients: MissingIngredients(pawn.Map, chosen))
            {
                Keep = order.Keep,
                CountsProduct = countsProduct,
                Product = production != null ? ProductName(production) : "",
                Changed = existing != null,
            };
            string? refusal = BillRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);
            if (production != null && order.Keep > 0)
                KeepInStock(production, order.Keep, countsProduct);
            if (existing == null)
                bench.BillStack.AddBill(bill);
            bool trackStock = production != null && countsProduct && order.Keep > 0;
            return new Done(BillRules.Queued(facts)) { Target = trackStock ? new BillTarget(bill.GetUniqueLoadID()) : null };
        }

        public static ActionResult Stop(Map map, IntVec3 center, StopBill order)
        {
            List<Building_WorkTable> benches = BenchesNearestFirst(map, center);
            if (benches.Count == 0)
                return new Refused(BillRules.NoBench);
            List<string> benchLabels = benches.Select(BenchLabel).Distinct().ToList();
            IReadOnlyList<string> benchMatches = NameMatching.Matching(order.Bench, benchLabels);
            if (benchMatches.Count == 0)
                return new Refused(BillRules.NoSuchBench(order.Bench, benchLabels));
            if (benchMatches.Count > 1)
                return new Refused(BillRules.SeveralBenches(order.Bench, benchMatches));
            List<Building_WorkTable> namedBenches = benches.Where(each => BenchLabel(each) == benchMatches[0]).ToList();
            foreach (Building_WorkTable bench in namedBenches)
            {
                List<Bill> bills = bench.BillStack.Bills.ToList();
                IReadOnlyList<string> recipeMatches = NameMatching.Matching(order.Recipe, bills.Select(each => RecipeLabel(each.recipe)).ToList());
                if (recipeMatches.Count == 0)
                    continue;
                Bill stopped = bills.First(each => RecipeLabel(each.recipe) == recipeMatches[0]);
                bench.BillStack.Delete(stopped);
                return new Done(BillRules.Stopped(recipeMatches[0], benchMatches[0], bench.Position.x, bench.Position.z));
            }
            List<string> billsThere = namedBenches.SelectMany(bench => bench.BillStack.Bills).Select(each => RecipeLabel(each.recipe)).Distinct().ToList();
            return new Refused(BillRules.NoBillToStop(order.Recipe, benchMatches[0], billsThere));
        }

        private static void KeepInStock(Bill_Production production, int keep, bool countsProduct)
        {
            if (countsProduct)
            {
                production.repeatMode = BillRepeatModeDefOf.TargetCount;
                production.targetCount = keep;
            }
            else
            {
                production.repeatMode = BillRepeatModeDefOf.Forever;
            }
        }

        public static List<Building_WorkTable> BenchesNearestFirst(Map map, IntVec3 from)
        {
            return map.listerBuildings.allBuildingsColonist
                .OfType<Building_WorkTable>()
                .Where(bench => bench.def.AllRecipes.Count > 0)
                .OrderBy(bench => bench.Position.DistanceToSquared(from))
                .ToList();
        }

        public static string BenchLabel(Building_WorkTable bench)
        {
            return bench.def.LabelCap.ToString();
        }

        public static List<string> OfferedRecipes(Building_WorkTable bench)
        {
            return bench.def.AllRecipes.Where(recipe => IsOffered(bench, recipe)).Select(RecipeLabel).ToList();
        }

        internal static string ProductName(Bill_Production bill)
        {
            return BillRules.ProductName(bill.recipe.WorkerCounter.ProductsDescription(bill), bill.recipe.ProducedThingDef?.label, RecipeLabel(bill.recipe));
        }

        private static string RecipeLabel(RecipeDef recipe)
        {
            return recipe.label.NullOrEmpty() ? recipe.defName : recipe.label;
        }

        private static bool IsOffered(Building_WorkTable bench, RecipeDef recipe)
        {
            return recipe.AvailableNow && recipe.AvailableOnNow(bench);
        }

        private static string ResearchStillNeeded(RecipeDef recipe)
        {
            var research = new List<ResearchProjectDef>();
            if (recipe.researchPrerequisite != null)
                research.Add(recipe.researchPrerequisite);
            if (recipe.researchPrerequisites != null)
                research.AddRange(recipe.researchPrerequisites);
            return string.Join(", ", research.Where(project => !project.IsFinished).Select(project => project.LabelCap.ToString()).Distinct());
        }

        internal static WorkTypeDef? WorkTypeFor(Building_WorkTable bench, RecipeDef recipe)
        {
            if (recipe.requiredGiverWorkType != null)
                return recipe.requiredGiverWorkType;
            return DefDatabase<WorkGiverDef>.AllDefsListForReading
                .FirstOrDefault(giver => giver.giverClass != null && typeof(WorkGiver_DoBill).IsAssignableFrom(giver.giverClass)
                    && giver.fixedBillGiverDefs != null && giver.fixedBillGiverDefs.Contains(bench.def))
                ?.workType;
        }

        internal static List<MissingIngredient> MissingIngredients(Map map, RecipeDef recipe)
        {
            List<Thing> items = map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver);
            var missing = new List<MissingIngredient>();
            foreach (IngredientCount ingredient in recipe.ingredients)
            {
                List<Thing> matching = items
                    .Where(thing => (ingredient.IsFixedIngredient || recipe.fixedIngredientFilter.Allows(thing)) && ingredient.filter.Allows(thing))
                    .ToList();
                if (matching.Any(thing => !thing.Position.Fogged(map)))
                    continue;
                missing.Add(new MissingIngredient(ingredient.filter.Summary, matching.Sum(thing => thing.stackCount)));
            }
            return missing;
        }
    }
}
