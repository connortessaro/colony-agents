using System.Linq;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class SettlingIn
    {
        public static bool IsRoofedBedroom(Room room)
        {
            return (room.Role == RoomRoleDefOf.Bedroom || room.Role == RoomRoleDefOf.Barracks) && !room.TouchesMapEdge && room.OpenRoofCount == 0;
        }

        public static bool CooksMeals(Building building)
        {
            return building is IBillGiver && building.def.AllRecipes.Any(MakesAMeal);
        }

        public static int MealBillsAt(IBillGiver bench)
        {
            return bench.BillStack.Bills.OfType<Bill_Production>().Count(bill => !bill.suspended && MakesAMeal(bill.recipe));
        }

        private static bool MakesAMeal(RecipeDef recipe)
        {
            return recipe.ProducedThingDef?.ingestible?.IsMeal == true;
        }
    }
}
