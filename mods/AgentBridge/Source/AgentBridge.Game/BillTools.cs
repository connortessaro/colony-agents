using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using RimWorld;
using Verse;

namespace AgentBridge.Game
{
    public static class BillTools
    {
        public static ToolResult ListBills(Json arguments)
        {
            Building? bench = BillGiverAt(arguments, out Refusal? refusal);
            if (bench == null)
            {
                return ToolResult.Refused(refusal!);
            }
            var giver = (IBillGiver)bench;
            return ToolResult.Done(BillRules.ListReply(bench.LabelCap, bench.ThingID, ReadBills(giver), RecipesOfferedNow(bench).Select(ReadRecipe)));
        }

        public static ToolResult AddBill(Json arguments)
        {
            Building? bench = BillGiverAt(arguments, out Refusal? refusal);
            if (bench == null)
            {
                return ToolResult.Refused(refusal!);
            }
            var giver = (IBillGiver)bench;
            string benchName = bench.LabelCap;
            string repeatMode = arguments.TextOrNull("repeatMode") ?? "forever";
            double? count = arguments.NumberOrNull("count");
            Refusal? badCount = BillRules.CheckCount(repeatMode, count);
            if (badCount != null)
            {
                return ToolResult.Refused(badCount);
            }
            List<RecipeDef> offered = RecipesOfferedNow(bench);
            string wanted = arguments.TextOrNull("recipe")!;
            RecipeSeen? chosen = BillRules.MatchRecipe(offered.Select(ReadRecipe), wanted);
            if (chosen == null)
            {
                return ToolResult.Refused(BillRules.UnknownRecipe(benchName, wanted, offered.Select(ReadRecipe)));
            }
            Refusal? full = BillRules.StackFull(benchName, giver.BillStack.Count, BillStack.MaxCount);
            if (full != null)
            {
                return ToolResult.Refused(full);
            }
            RecipeDef recipe = offered.First(candidate => candidate.defName == chosen.DefName);
            BillRepeatModeDef mode = DefDatabase<BillRepeatModeDef>.GetNamed(BillRepeatModes.DefName(repeatMode));
            Bill bill = recipe.MakeNewBill();
            if (bill is Bill_Production production)
            {
                if (mode == BillRepeatModeDefOf.TargetCount && !recipe.WorkerCounter.CanCountProducts(production))
                {
                    return ToolResult.Refused(new Refusal(RefusalCode.NotNow, recipe.LabelCap + " cannot count its products, so untilYouHave does not work.", "Use forever or count."));
                }
                production.repeatMode = mode;
                if (mode == BillRepeatModeDefOf.RepeatCount)
                {
                    production.repeatCount = (int)count!.Value;
                }
                if (mode == BillRepeatModeDefOf.TargetCount)
                {
                    production.targetCount = (int)count!.Value;
                }
            }
            else if (mode != BillRepeatModeDefOf.Forever)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NotNow, recipe.LabelCap + " makes a bill without a repeat mode.", "Leave out repeatMode and count."));
            }

            List<BillSeen> before = ReadBills(giver);
            giver.BillStack.AddBill(bill);
            List<BillSeen> after = ReadBills(giver);

            string message = "Added " + bill.LabelCap + " to " + benchName + ".";
            if (!bench.Map.mapPawns.FreeColonists.Any(colonist => recipe.PawnSatisfiesSkillRequirements(colonist)))
            {
                message += " No colonist has the skill this recipe needs, so nobody will work it yet.";
            }
            return ToolResult.Done(BillRules.AddReply(benchName, bench.ThingID, ReadBill(bill), before, after, message));
        }

        private static Building? BillGiverAt(Json arguments, out Refusal? refusal)
        {
            refusal = null;
            Map? map = Find.CurrentMap;
            if (map == null)
            {
                refusal = new Refusal(RefusalCode.NoGame, "No map is loaded.", "Load a save first.");
                return null;
            }
            IntVec3 cell = MapTools.CellArgument(arguments, "x", "z");
            if (!cell.InBounds(map))
            {
                refusal = MapTools.OutsideMap(map, "(" + cell.x + ", " + cell.z + ")");
                return null;
            }
            List<Thing> thingsOnCell = cell.GetThingList(map);
            Building? bench = thingsOnCell.OfType<Building>().FirstOrDefault(building => building is IBillGiver);
            if (bench == null)
            {
                refusal = BillRules.NoBillGiver(cell.x, cell.z, thingsOnCell.Select(thing => thing.LabelShort).ToList());
            }
            return bench;
        }

        private static List<RecipeDef> RecipesOfferedNow(Building bench)
        {
            return bench.def.AllRecipes.Where(recipe => recipe.AvailableNow && recipe.AvailableOnNow(bench)).ToList();
        }

        private static RecipeSeen ReadRecipe(RecipeDef recipe)
        {
            return new RecipeSeen { DefName = recipe.defName, Label = recipe.LabelCap };
        }

        private static List<BillSeen> ReadBills(IBillGiver giver)
        {
            return giver.BillStack.Bills.Select(ReadBill).ToList();
        }

        private static BillSeen ReadBill(Bill bill)
        {
            var seen = new BillSeen { Label = bill.LabelCap, Recipe = bill.recipe.defName, Suspended = bill.suspended };
            if (bill is Bill_Production production)
            {
                seen.RepeatMode = BillRepeatModes.NameOf(production.repeatMode.defName);
                if (production.repeatMode == BillRepeatModeDefOf.RepeatCount)
                {
                    seen.Count = production.repeatCount;
                }
                if (production.repeatMode == BillRepeatModeDefOf.TargetCount)
                {
                    seen.Count = production.targetCount;
                }
            }
            return seen;
        }
    }
}
