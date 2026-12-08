using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class DefensesReader
    {
        private const string SecurityCategory = "Security";

        public static IReadOnlyList<DefenseReading> Read(Map map)
        {
            return map.listerBuildings.allBuildingsColonist
                .Where(building => building.def.designationCategory?.defName == SecurityCategory)
                .Select(Reading)
                .ToList();
        }

        private static DefenseReading Reading(Building building)
        {
            var reading = new DefenseReading(building.LabelNoCount, building.Position.x, building.Position.z);
            return building is Building_Turret turret ? reading with { Turret = State(turret) } : reading;
        }

        private static TurretState State(Building_Turret turret)
        {
            if (turret.TryGetComp<CompBreakdownable>() is { BrokenDown: true })
                return TurretState.BrokenDown;
            if (turret.TryGetComp<CompPowerTrader>() is { PowerOn: false })
                return TurretState.NoPower;
            if (turret.TryGetComp<CompRefuelable>() is { HasFuel: false })
                return TurretState.NoFuel;
            if (turret.AttackVerb?.EquipmentSource is ThingWithComps gun && Ammo.MagazineEmpty(gun))
                return TurretState.NoAmmo;
            if (turret.TryGetComp<CompMannable>() is { MannedNow: false })
                return TurretState.NeedsAColonistToManIt;
            return TurretState.Ready;
        }
    }
}
