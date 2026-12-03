using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using AgentBridge.Core;
using RimWorld;
using Verse;

namespace AgentBridge.Game
{
    // Reads RimWorld into the plain records Core understands. Every method
    // here runs on the main thread, inside the pump or the tick watcher.
    public static class Readers
    {
        public static ClockSeen ReadClock()
        {
            var seen = new ClockSeen();
            TickManager ticks = Find.TickManager;
            if (Current.ProgramState != ProgramState.Playing || Current.Game == null || Find.CurrentMap == null)
            {
                return seen;
            }
            seen.GameLoaded = true;
            seen.Tick = ticks.TicksGame;
            seen.Day = GenDate.DayOfQuadrum(ticks.TicksGame, 0f);
            seen.Quadrum = GenDate.Quadrum(ticks.TicksGame, 0f).ToString();
            seen.Year = GenDate.YearsPassed + 5500;
            seen.Hour = GenDate.HourOfDay(ticks.TicksGame, 0f);
            if (ticks.Paused || ticks.CurTimeSpeed == TimeSpeed.Paused)
            {
                seen.Speed = "paused";
            }
            else
            {
                seen.Speed = ticks.CurTimeSpeed.ToString().ToLowerInvariant();
            }
            seen.DialogForcePause = Find.WindowStack.WindowsForcePause;
            seen.LoadingForcePause = LongEventHandler.ForcePause;
            seen.PausedByAgent = TickWatcher.PausedByAgent;
            return seen;
        }

        public static Observation ReadObservation(long tick, Sections sections)
        {
            var seen = new Observation { Tick = tick };
            Map map = Find.CurrentMap;
            if (map == null)
            {
                return seen;
            }
            Faction player = Faction.OfPlayer;
            foreach (Pawn pawn in map.mapPawns.FreeColonistsSpawned)
            {
                seen.Colonists.Add(ReadColonist(pawn));
            }
            if (sections.FiresAndBeds)
            {
                seen.Fires = new List<SpotSeen>();
                foreach (Thing fire in map.listerThings.ThingsOfDef(ThingDefOf.Fire))
                {
                    seen.Fires.Add(new SpotSeen { Id = fire.ThingID, Label = fire.Label, X = fire.Position.x, Z = fire.Position.z });
                }
                seen.Beds = new List<SpotSeen>();
                foreach (Thing thing in map.listerThings.AllThings)
                {
                    if (thing is Building_Bed bed)
                    {
                        seen.Beds.Add(new SpotSeen { Id = bed.ThingID, Label = bed.LabelShort, X = bed.Position.x, Z = bed.Position.z });
                    }
                }
            }
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn.Dead || pawn.Downed || pawn.Faction == player || !pawn.HostileTo(player))
                {
                    continue;
                }
                seen.Hostiles.Add(ReadHostile(pawn));
            }
            if (sections.Food)
            {
                double nutrition = 0;
                foreach (Thing thing in map.listerThings.AllThings)
                {
                    if (thing is Corpse || !thing.def.IsNutritionGivingIngestible || thing.def.IsDrug)
                    {
                        continue;
                    }
                    nutrition += thing.def.ingestible.CachedNutrition * thing.stackCount;
                }
                seen.Food = new FoodSeen { Nutrition = nutrition, Eaters = seen.Colonists.Count };
            }
            return seen;
        }

        private static ColonistSeen ReadColonist(Pawn pawn)
        {
            var seen = new ColonistSeen
            {
                Id = PawnId(pawn),
                Name = pawn.LabelShort,
                X = pawn.Position.x,
                Z = pawn.Position.z,
                Downed = pawn.Downed,
                MentalState = pawn.InMentalState ? pawn.MentalStateDef.defName : null,
                TicksUntilBleedOut = HealthUtility.TicksUntilDeathDueToBloodLoss(pawn),
            };
            if (pawn.jobs?.curJob != null)
            {
                seen.JobId = pawn.jobs.curJob.loadID;
                seen.JobText = pawn.jobs.curDriver?.GetReport() ?? pawn.jobs.curJob.def.defName;
            }
            foreach (Hediff hediff in pawn.health.hediffSet.hediffs)
            {
                if (hediff is Hediff_Injury || hediff.BleedRate > 0f)
                {
                    seen.Injuries.Add(new InjurySeen
                    {
                        Id = hediff.loadID,
                        Label = hediff.Label,
                        Part = hediff.Part?.LabelShort ?? "",
                        Severity = hediff.Severity,
                    });
                }
            }
            return seen;
        }

        private static List<HeldItemSeen> ReadHeld(Pawn pawn)
        {
            var held = new List<HeldItemSeen>();
            var seen = new HashSet<string>();
            if (pawn.equipment != null)
            {
                foreach (ThingWithComps thing in pawn.equipment.AllEquipmentListForReading)
                {
                    AddHeld(held, seen, pawn, thing, "equipment");
                }
            }
            if (pawn.apparel != null)
            {
                foreach (Apparel thing in pawn.apparel.WornApparel)
                {
                    AddHeld(held, seen, pawn, thing, "apparel");
                }
            }
            if (pawn.inventory != null)
            {
                foreach (Thing thing in pawn.inventory.innerContainer)
                {
                    AddHeld(held, seen, pawn, thing, "inventory");
                }
            }
            foreach (ThingComp comp in pawn.AllComps)
            {
                foreach (Thing thing in CompHeldThings(comp))
                {
                    AddHeld(held, seen, pawn, thing, comp.GetType().Name);
                }
            }
            return held;
        }

        private static void AddHeld(List<HeldItemSeen> held, HashSet<string> seen, Pawn pawn, Thing? thing, string where)
        {
            if (thing == null || thing is Pawn || thing == pawn)
            {
                return;
            }
            if (!seen.Add(thing.ThingID))
            {
                return;
            }
            held.Add(new HeldItemSeen
            {
                Label = thing.Label,
                Where = where,
                Count = thing.stackCount,
                Def = thing.def.defName,
            });
            if (thing is ThingWithComps withComps)
            {
                foreach (ThingComp comp in withComps.AllComps)
                {
                    foreach (Thing inner in CompHeldThings(comp))
                    {
                        AddHeld(held, seen, pawn, inner, comp.GetType().Name);
                    }
                }
            }
        }

        private static IEnumerable<Thing> CompHeldThings(ThingComp comp)
        {
            var found = new List<Thing>();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            foreach (var field in comp.GetType().GetFields(flags))
            {
                CollectThings(field.GetValue(comp), found);
            }
            foreach (var property in comp.GetType().GetProperties(flags))
            {
                if (property.GetIndexParameters().Length > 0)
                {
                    continue;
                }
                try
                {
                    CollectThings(property.GetValue(comp), found);
                }
                catch
                {
                }
            }
            return found;
        }

        private static void CollectThings(object? value, List<Thing> found)
        {
            if (value is Thing thing)
            {
                found.Add(thing);
                return;
            }
            if (value == null || value is string)
            {
                return;
            }
            if (value is System.Collections.IEnumerable sequence)
            {
                foreach (object? element in sequence)
                {
                    if (element is Thing elementThing)
                    {
                        found.Add(elementThing);
                    }
                }
            }
        }

        private static HostileSeen ReadHostile(Pawn pawn)        {            bool manhunter = pawn.InAggroMentalState && pawn.MentalStateDef != null && pawn.MentalStateDef.IsAggro;
            return new HostileSeen
            {
                Id = PawnId(pawn),
                Label = pawn.LabelShort,
                Kind = pawn.RaceProps.Humanlike ? "human" : "animal",
                Why = manhunter ? "manhunter" : "faction",
                X = pawn.Position.x,
                Z = pawn.Position.z,
                Downed = pawn.Downed,
                MoveSpeedCellsPerSecond = pawn.GetStatValue(StatDefOf.MoveSpeed),
            };
        }


        // fighters for compare_pawns: colonists plus standing hostiles, so a
        // colonist can be compared against a raider (the design's own example)
        public static List<FighterSeen> ReadHostileFighters()
        {
            var fighters = new List<FighterSeen>();
            Map? map = Find.CurrentMap;
            if (map == null)
            {
                return fighters;
            }
            Faction player = Faction.OfPlayer;
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn.Dead || pawn.Downed || pawn.Faction == player || !pawn.HostileTo(player))
                {
                    continue;
                }
                var hostile = ReadHostile(pawn);
                fighters.Add(new FighterSeen
                {
                    Id = hostile.Id,
                    X = hostile.X,
                    Z = hostile.Z,
                    MoveSpeedCellsPerSecond = hostile.MoveSpeedCellsPerSecond,
                    HealthFraction = pawn.health.summaryHealth.SummaryHealthPercent,
                    HoursToBleedOut = Facts.HoursToBleedOut(HealthUtility.TicksUntilDeathDueToBloodLoss(pawn)),
                    WeaponLabel = pawn.equipment?.Primary?.Label,
                    RangeCells = pawn.equipment?.Primary == null ? null : WeaponRangeCells(pawn.equipment.Primary),
                    RangedDamagePerSecond = pawn.equipment?.Primary == null ? null : DamagePerSeconds(pawn, pawn.equipment.Primary).Ranged,
                    MeleeDamagePerSecond = MeleeDamagePerSecond(pawn),
                });
            }
            return fighters;
        }

        private static double? MeleeDamagePerSecond(Pawn pawn)
        {
            double? best = null;
            foreach (Verb verb in pawn.VerbTracker.AllVerbs)
            {
                if (!verb.IsMeleeAttack)
                {
                    continue;
                }
                double seconds = verb.verbProps.warmupTime + verb.verbProps.AdjustedCooldownTicks(verb, pawn) / 60f;
                if (seconds <= 0)
                {
                    seconds = 1;
                }
                double perSecond = verb.verbProps.AdjustedMeleeDamageAmount(verb, pawn) / seconds;
                best = best == null ? perSecond : Math.Max(best.Value, perSecond);
            }
            return best;
        }

        public static SnapshotSeen ReadSnapshot()
        {
            var seen = new SnapshotSeen();
            Map map = Find.CurrentMap;
            if (map == null)
            {
                return seen;
            }
            Faction player = Faction.OfPlayer;
            foreach (Pawn pawn in map.mapPawns.FreeColonistsSpawned)
            {
                var record = new ColonistRecord
                {
                    Id = PawnId(pawn),
                    Name = pawn.LabelShort,
                    X = pawn.Position.x,
                    Z = pawn.Position.z,
                    Drafted = pawn.Drafted,
                    Downed = pawn.Downed,
                    MentalState = pawn.InMentalState ? pawn.MentalStateDef.defName : null,
                    HealthFraction = pawn.health.summaryHealth.SummaryHealthPercent,
                    PainFraction = System.Math.Min(1f, pawn.health.hediffSet.PainTotal),
                    MoveSpeedCellsPerSecond = pawn.GetStatValue(StatDefOf.MoveSpeed),
                    BleedRatePerDay = pawn.health.hediffSet.BleedRateTotal,
                    TicksUntilBleedOut = HealthUtility.TicksUntilDeathDueToBloodLoss(pawn),
                    SelfTend = pawn.playerSettings.selfTend,
                    DoctorWorkDisabled = pawn.WorkTagIsDisabled(WorkTags.Caring),
                    MedicineSkill = pawn.skills?.GetSkill(SkillDefOf.Medicine)?.Level,
                    FoodFraction = pawn.needs?.food?.CurLevelPercentage,
                    RestFraction = pawn.needs?.rest?.CurLevelPercentage,
                    MoodFraction = pawn.needs?.mood?.CurLevelPercentage,
                    BreakThresholdFraction = pawn.mindState?.mentalBreaker?.BreakThresholdMinor,
                };
                if (pawn.jobs?.curJob != null)
                {
                    record.JobKind = pawn.jobs.curJob.def.defName;
                    record.JobText = pawn.jobs.curDriver?.GetReport() ?? pawn.jobs.curJob.def.defName;
                    Thing? target = pawn.jobs.curJob.targetA.Thing;
                    record.JobTargetId = target == null ? null : target.ThingID;
                }
                if (pawn.story?.traits != null)
                {
                    foreach (Trait trait in pawn.story.traits.allTraits)
                    {
                        record.Traits.Add(trait.Label);
                    }
                }
                ThingWithComps weapon = pawn.equipment?.Primary;
                if (weapon != null)
                {
                    record.WeaponLabel = weapon.Label;
                    record.WeaponRangeCells = WeaponRangeCells(weapon);
                    (record.RangedDamagePerSecond, record.MeleeDamagePerSecond) = DamagePerSeconds(pawn, weapon);
                }
                record.Held = ReadHeld(pawn);
                foreach (Hediff hediff in pawn.health.hediffSet.hediffs)
                {
                    if (hediff.def == HediffDefOf.BloodLoss)
                    {
                        record.BloodLossFraction = hediff.Severity;
                    }
                    record.Injuries.Add(new InjurySeen
                    {
                        Id = hediff.loadID,
                        Label = hediff.Label,
                        Part = hediff.Part?.LabelShort ?? "",
                        Severity = hediff.Severity,
                        Bleeding = hediff.Bleeding,
                        Tended = TendedState(hediff),
                    });
                }
                if (pawn.skills != null)
                {
                    foreach (SkillRecord skill in pawn.skills.skills)
                    {
                        record.Skills[skill.def.defName] = skill.Level;
                    }
                }
                if (pawn.workSettings != null)
                {
                    foreach (WorkTypeDef workType in DefDatabase<WorkTypeDef>.AllDefs)
                    {
                        record.Work[workType.defName] = pawn.workSettings.GetPriority(workType);
                    }
                }
                seen.Colonists.Add(record);
            }
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn.Dead || pawn.Downed || pawn.Faction == player || !pawn.HostileTo(player))
                {
                    continue;
                }
                seen.Hostiles.Add(ReadHostile(pawn));
            }
            seen.Dialogs = ReadDialogs();
            return seen;
        }

        private static (double? Ranged, double? Melee) DamagePerSeconds(Pawn pawn, ThingWithComps weapon)
        {
            double? ranged = null;
            foreach (VerbProperties verb in weapon.def.Verbs)
            {
                if (!verb.Ranged || verb.defaultProjectile == null || verb.defaultProjectile.projectile == null)
                {
                    continue;
                }
                double seconds = verb.warmupTime + verb.defaultCooldownTime + verb.ticksBetweenBurstShots * verb.burstShotCount / 60f;
                if (seconds <= 0)
                {
                    seconds = 1;
                }
                double damage = verb.defaultProjectile.projectile.GetDamageAmount(weapon, new System.Text.StringBuilder());
                double perSecond = damage * verb.burstShotCount / seconds;
                ranged = ranged == null ? perSecond : Math.Max(ranged.Value, perSecond);
            }
            double? melee = null;
            foreach (Verb verb in pawn.VerbTracker.AllVerbs)
            {
                if (!verb.IsMeleeAttack)
                {
                    continue;
                }
                double seconds = verb.verbProps.warmupTime + verb.verbProps.AdjustedCooldownTicks(verb, pawn) / 60f;
                if (seconds <= 0)
                {
                    seconds = 1;
                }
                double perSecond = verb.verbProps.AdjustedMeleeDamageAmount(verb, pawn) / seconds;
                melee = melee == null ? perSecond : Math.Max(melee.Value, perSecond);
            }
            return (ranged, melee);
        }

        private static bool TendedState(Hediff hediff)
        {
            var tendComp = hediff.TryGetComp<HediffComp_TendDuration>();
            return tendComp == null || tendComp.IsTended;
        }

        private static double? WeaponRangeCells(ThingWithComps weapon)
        {
            float? best = null;
            foreach (VerbProperties verb in weapon.def.Verbs)
            {
                if (verb.range > 0f && (best == null || verb.range > best))
                {
                    best = verb.range;
                }
            }
            return best == null ? null : Facts.Round(best.Value, 1);
        }

        public static List<DialogSeen> ReadDialogs()
        {
            var dialogs = new List<DialogSeen>();
            foreach (Window window in Find.WindowStack.Windows)
            {
                if (!window.forcePause)
                {
                    continue;
                }
                var seen = new DialogSeen
                {
                    WindowId = window.ID,
                    Kind = window.GetType().Name,
                };
                PropertyInfo? title = window.GetType().GetProperty("DialogTitle");
                if (title != null)
                {
                    seen.Title = title.GetValue(window) as string;
                }
                dialogs.Add(seen);
            }
            return dialogs;
        }

        public static ServerInfoSeen ReadServerInfo(IEnumerable<string> disabledTools, int passed, List<string> failed)
        {
            var seen = new ServerInfoSeen();
            seen.GameVersion = VersionControl.CurrentVersionStringWithRev;
            seen.GameLoaded = Current.Game != null && Find.CurrentMap != null;
            seen.Colony = Current.Game == null ? null : (Current.Game.World?.info?.name ?? null);
            foreach (ModMetaData mod in ModsConfig.ActiveModsInLoadOrder)
            {
                seen.Mods.Add(mod.PackageId);
            }
            seen.SelfCheckPassed = passed;
            seen.SelfCheckFailed = failed;
            foreach (string tool in disabledTools)
            {
                seen.DisabledTools.Add(tool);
            }
            return seen;
        }

        public static string PawnId(Pawn pawn)
        {
            return pawn.def.defName + pawn.thingIDNumber;
        }
    }
}
