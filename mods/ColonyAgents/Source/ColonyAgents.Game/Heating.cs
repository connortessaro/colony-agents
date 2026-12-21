using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using Verse;

namespace ColonyAgents.Game
{
    public static class Heating
    {
        public static ActionResult Place(Pawn pawn, PlaceHeater order)
        {
            Map? map = pawn.MapHeld;
            if (map == null)
                return new Refused("you are not on a map");
            var cell = new IntVec3(order.CellX, 0, order.CellZ);
            bool onTheMap = cell.InBounds(map);
            Room? room = onTheMap ? cell.GetRoom(map) : null;
            var facts = new HeatFacts(
                order.CellX,
                order.CellZ,
                OpenToTheOutside: room != null && room.UsesOutdoorTemperature,
                ElectricityResearched: ThingDefOf.Heater.IsResearchFinished,
                PoweredConduitNear: onTheMap && Powered(PowerConnectionMaker.BestTransmitterForConnector(cell, map)),
                HeaterSkillNeeded: ThingDefOf.Heater.constructionSkillPrerequisite,
                BestConstructionSkill: Construction.BestConstructionSkill(map),
                CampfireWoodPerDay: (int)Math.Round(ThingDefOf.Campfire.GetCompProperties<CompProperties_Refuelable>().fuelConsumptionRate),
                HeaterMaterialsShort: BuildRules.Short(Buildables.Read(ThingDefOf.Heater, map, new Dictionary<ThingDef, int>()).Choices.Single().Materials));
            string? refusal = HeatRules.Refusal(facts);
            if (refusal != null)
                return new Refused(refusal);
            ThingDef source = HeatRules.Source(facts) == HeatSource.Heater ? ThingDefOf.Heater : ThingDefOf.Campfire;
            ActionResult placed = BuildFacingTheFirstWayThatFits(pawn, source, order);
            return placed is Done done ? new Done(done.Description + "; " + HeatRules.Note(facts)) : placed;
        }

        private static ActionResult BuildFacingTheFirstWayThatFits(Pawn pawn, ThingDef source, PlaceHeater order)
        {
            ActionResult? refusedFacingNorth = null;
            foreach (Facing facing in Enum.GetValues(typeof(Facing)))
            {
                ActionResult placed = Construction.Build(pawn, new PlaceBuilding(source.label, order.CellX, order.CellZ, facing));
                if (placed is Done)
                    return placed;
                refusedFacingNorth ??= placed;
            }
            return refusedFacingNorth!;
        }

        private static bool Powered(CompPower? transmitter)
        {
            PowerNet? net = transmitter?.PowerNet;
            return net != null && (net.CurrentEnergyGainRate() > 0f || net.CurrentStoredEnergy() > 0f);
        }
    }
}
