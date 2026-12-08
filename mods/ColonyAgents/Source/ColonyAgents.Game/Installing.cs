using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Installing
    {
        public static List<MinifiedThing> Waiting(Map map)
        {
            return map.listerThings.ThingsInGroup(ThingRequestGroup.MinifiedThing)
                .OfType<MinifiedThing>()
                .Where(item => item.Spawned && !item.Position.Fogged(map) && InstallBlueprintUtility.ExistingBlueprintFor(item) == null)
                .ToList();
        }

        public static string Label(MinifiedThing item)
        {
            return item.InnerThing.def.label;
        }

        public static ActionResult Install(Map map, InstallItem order)
        {
            List<MinifiedThing> waiting = Waiting(map);
            List<string> labels = waiting.Select(Label).Distinct().ToList();
            IReadOnlyList<string> matches = NameMatching.Matching(NameMatching.WithoutCellAndStackCount(order.Item), labels);
            if (matches.Count == 0)
                return new Refused(InstallRules.NoSuchItem(order.Item, labels));
            var cell = new IntVec3(order.CellX, 0, order.CellZ);
            MinifiedThing item = waiting.Where(each => Label(each) == matches[0]).OrderBy(each => each.Position.DistanceToSquared(cell)).First();
            ThingDef def = item.InnerThing.def;
            if (!cell.InBounds(map))
                return new Refused(InstallRules.CannotPlace(matches[0], order.CellX, order.CellZ, "the cell is outside the map"));
            Rot4 rotation = def.defaultPlacingRot;
            AcceptanceReport placement = GenConstruct.CanPlaceBlueprintAt(def, cell, rotation, map, false, item, item.InnerThing);
            if (!placement.Accepted)
                return new Refused(InstallRules.CannotPlace(matches[0], order.CellX, order.CellZ, placement.Reason.NullOrEmpty() ? "the game does not allow it there" : placement.Reason));
            GenSpawn.WipeExistingThings(cell, rotation, def.installBlueprintDef, map, DestroyMode.Deconstruct);
            GenConstruct.PlaceBlueprintForInstall(item, cell, map, rotation, Faction.OfPlayer);
            item.SetForbidden(false, false);
            return InstallRules.Placed(matches[0], order.CellX, order.CellZ);
        }
    }
}
