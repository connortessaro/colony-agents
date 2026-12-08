using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Clothing
    {
        private static readonly string[] CategoriesOfGearThatHoldsAmmo = { "ApparelUtility", "Loadout" };

        public static ClothingFacts Read(IReadOnlyList<Pawn> colonists)
        {
            return new ClothingFacts(Labels(Policies()), colonists.Select(Clothes).ToList());
        }

        public static ActionResult Dress(List<Pawn> colonists, DressColonist order)
        {
            ColonistsPick colonistsPick = ColonistsPicking.Pick(order.Colonist, colonists.Select(pawn => pawn.Name.ToStringShort).ToList());
            if (colonistsPick is ColonistsRefused colonistsRefused)
                return new Refused(colonistsRefused.Reason);
            List<ApparelPolicy> policies = Policies();
            PolicyPick policyPick = ApparelRules.PickToDress(order.Policy, Labels(policies));
            if (policyPick is PolicyRefused policyRefused)
                return new Refused(policyRefused.Reason);
            ApparelPolicy policy = policies.First(each => each.label == ((PolicyFound)policyPick).Label);
            IReadOnlyList<string> names = ((ColonistsFound)colonistsPick).Names;
            foreach (Pawn pawn in colonists.Where(pawn => names.Contains(pawn.Name.ToStringShort)))
                if (pawn.outfits != null)
                    pawn.outfits.CurrentApparelPolicy = policy;
            return new Done(ApparelRules.Dressed(names, policy.label));
        }

        public static ActionResult ChangePolicy(ChangeApparelPolicy order)
        {
            List<ThingDef> apparel = ThingCategoryDefOf.Apparel.DescendantThingDefs.Where(def => !string.IsNullOrEmpty(def.label)).Distinct().ToList();
            List<ThingCategoryDef> categories = ThingCategoryDefOf.Apparel.ThisAndChildCategoryDefs
                .Where(category => !string.IsNullOrEmpty(category.label))
                .ToList();
            List<string> categoryLabels = categories.Select(category => category.label).Distinct().ToList();
            StorageTarget target = StorageRules.PickTarget(order.What, categoryLabels, apparel.Select(def => def.label).Distinct().ToList());
            if (target is NoStorageTarget none)
                return new Refused(StorageRules.NotStorable(order.What, none, categoryLabels));

            List<ApparelPolicy> policies = Policies();
            PolicyPick pick = ApparelRules.PickToChange(order.Policy, Labels(policies));
            ApparelPolicy policy = pick is PolicyToMake toMake ? MakePolicy(toMake.Label) : policies.First(each => each.label == ((PolicyFound)pick).Label);

            ThingFilter filter = policy.filter;
            List<SpecialThingFilterDef> keepSpecialFilters = DefDatabase<SpecialThingFilterDef>.AllDefsListForReading;
            if (order.Rule == StorageRule.Only)
                filter.SetDisallowAll(GearThatHoldsAmmo().Where(filter.Allows).ToList(), keepSpecialFilters);
            bool allow = order.Rule != StorageRule.Disallow;
            List<string> changed = new List<string>();
            switch (target)
            {
                case AllStorable:
                    filter.SetAllow(ThingCategoryDefOf.Apparel, allow, null, keepSpecialFilters);
                    break;
                case StorageCategory category:
                    ThingCategoryDef categoryDef = categories.First(each => each.label == category.Label);
                    filter.SetAllow(categoryDef, allow, null, keepSpecialFilters);
                    changed = categoryDef.DescendantThingDefs.Select(def => def.label).Distinct().ToList();
                    break;
                case StorageThing thing:
                    foreach (ThingDef def in apparel.Where(each => each.label == thing.Label))
                        filter.SetAllow(def, allow);
                    changed.Add(thing.Label);
                    break;
            }
            List<string> allowed = apparel.Where(filter.Allows).Select(def => def.label).Distinct().ToList();
            List<string> refused = apparel.Where(def => !filter.Allows(def)).Select(def => def.label).Distinct().Except(allowed).ToList();
            return new Done(ApparelRules.PolicyNow(policy.label, pick is PolicyToMake, changed, allowed, refused));
        }

        private static ApparelPolicy MakePolicy(string label)
        {
            ApparelPolicy policy = Current.Game.outfitDatabase.MakeNewOutfit();
            policy.label = label;
            policy.filter.SetAllow(SpecialThingFilterDefOf.AllowDeadmansApparel, false);
            return policy;
        }

        private static IEnumerable<ThingDef> GearThatHoldsAmmo()
        {
            return CategoriesOfGearThatHoldsAmmo
                .Select(name => DefDatabase<ThingCategoryDef>.GetNamedSilentFail(name))
                .Where(category => category != null)
                .SelectMany(category => category.DescendantThingDefs);
        }

        private static ColonistClothes Clothes(Pawn pawn)
        {
            FloatRange comfort = pawn.ComfortableTemperatureRange();
            List<string> worn = pawn.apparel?.WornApparel.Select(piece => GenLabel.ThingLabel(piece.def, piece.Stuff)).ToList() ?? new List<string>();
            return new ColonistClothes(pawn.Name.ToStringShort, pawn.outfits?.CurrentApparelPolicy?.label, worn, comfort.min, comfort.max);
        }

        private static List<ApparelPolicy> Policies()
        {
            return Current.Game.outfitDatabase.AllOutfits;
        }

        private static List<string> Labels(List<ApparelPolicy> policies)
        {
            return policies.Select(policy => policy.label).ToList();
        }
    }
}
