using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Stockpiles
    {
        public static ActionResult Accept(Map map, SetAccepts order)
        {
            Zone_Stockpile? stockpile = PickStockpile(map, order.Stockpile, out string refusal);
            if (stockpile == null)
                return new Refused(refusal);
            ThingFilter storable = stockpile.GetParentStoreSettings().filter;
            List<ThingCategoryDef> categories = StorableCategories(storable);
            List<ThingDef> things = storable.AllowedThingDefs.Where(def => !string.IsNullOrEmpty(def.label)).ToList();
            List<string> categoryLabels = categories.Select(category => category.label).ToList();
            StorageTarget target = StorageRules.PickTarget(order.What, categoryLabels, things.Select(def => def.label).ToList());
            if (target is NoStorageTarget none)
                return new Refused(StorageRules.NotStorable(order.What, none, categoryLabels));

            ThingFilter filter = stockpile.settings.filter;
            if (order.Rule == StorageRule.Only)
                filter.SetDisallowAll();
            bool allow = order.Rule != StorageRule.Disallow;
            switch (target)
            {
                case AllStorable when allow:
                    filter.SetAllowAll(storable);
                    break;
                case AllStorable:
                    filter.SetDisallowAll();
                    break;
                case StorageCategory category:
                    filter.SetAllow(categories.First(each => each.label == category.Label), allow);
                    break;
                case StorageThing thing:
                    filter.SetAllow(things.First(each => each.label == thing.Label), allow);
                    break;
            }
            return new Done(StorageRules.NowAccepts(stockpile.label, Reading(stockpile).Categories)) { Target = new StockpileTarget(stockpile.ID) };
        }

        public static ActionResult SetPriority(Map map, SetStockpilePriority order)
        {
            Zone_Stockpile? stockpile = PickStockpile(map, order.Stockpile, out string refusal);
            if (stockpile == null)
                return new Refused(refusal);
            var before = (StockpilePriority)(int)stockpile.settings.Priority;
            stockpile.settings.Priority = (StoragePriority)(int)order.Priority;
            return new Done(StorageRules.PrioritySet(stockpile.label, before, order.Priority));
        }

        public static StockpileReading Reading(Zone_Stockpile stockpile)
        {
            ThingFilter storable = stockpile.GetParentStoreSettings().filter;
            ThingFilter filter = stockpile.settings.filter;
            List<CategoryAccepts> categories = ThingCategoryNodeDatabase.RootNode.catDef.childCategories
                .Select(category => Accepts(category, filter, storable, withChildren: true))
                .OfType<CategoryAccepts>()
                .ToList();
            return new StockpileReading((StockpilePriority)(int)stockpile.settings.Priority, categories);
        }

        private static CategoryAccepts? Accepts(ThingCategoryDef category, ThingFilter filter, ThingFilter storable, bool withChildren)
        {
            List<ThingDef> defs = category.DescendantThingDefs.Where(storable.Allows).Distinct().ToList();
            if (defs.Count == 0 || string.IsNullOrEmpty(category.label))
                return null;
            int allowed = defs.Count(filter.Allows);
            Acceptance state = allowed == defs.Count ? Acceptance.All : allowed == 0 ? Acceptance.None : Acceptance.Some;
            List<CategoryAccepts> children = withChildren
                ? category.childCategories.Select(child => Accepts(child, filter, storable, withChildren: false)).OfType<CategoryAccepts>().ToList()
                : new List<CategoryAccepts>();
            return new CategoryAccepts(category.label, state) { Children = children };
        }

        private static Zone_Stockpile? PickStockpile(Map map, string asked, out string refusal)
        {
            List<Zone_Stockpile> stockpiles = map.zoneManager.AllZones.OfType<Zone_Stockpile>().ToList();
            ZonePick pick = StorageRules.PickZone(asked, stockpiles.Select(stockpile => stockpile.label).ToList(), "stockpile");
            refusal = pick is ZoneNotPicked notPicked ? notPicked.Reason : "";
            return pick is ZonePicked picked ? stockpiles.First(stockpile => stockpile.label == picked.Label) : null;
        }

        private static List<ThingCategoryDef> StorableCategories(ThingFilter storable)
        {
            var found = new List<ThingCategoryDef>();
            var waiting = new Queue<ThingCategoryDef>(ThingCategoryNodeDatabase.RootNode.catDef.childCategories);
            while (waiting.Count > 0)
            {
                ThingCategoryDef category = waiting.Dequeue();
                if (!string.IsNullOrEmpty(category.label) && category.DescendantThingDefs.Any(storable.Allows))
                    found.Add(category);
                foreach (ThingCategoryDef child in category.childCategories)
                    waiting.Enqueue(child);
            }
            return found;
        }
    }
}
