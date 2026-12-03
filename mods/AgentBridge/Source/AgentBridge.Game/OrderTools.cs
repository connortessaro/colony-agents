using System;
using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace AgentBridge.Game
{
    public static class OrderTools
    {
        private const float StandableSearchRadius = 2.9f;

        private sealed class OrderPlan
        {
            public Job? Job;
            public string Message = "";
            public Refusal? Refusal;
            public Func<string?>? ReasonAfterDraft;
            public Thing? ThingToAllow;
            public bool Instantly;

            public static OrderPlan Refuse(string code, string message, string hint) => new OrderPlan { Refusal = new Refusal(code, message, hint) };

            public static OrderPlan Take(Job job, string message) => new OrderPlan { Job = job, Message = message };

            public static OrderPlan AlreadyDone(string message) => new OrderPlan { Message = message };
        }

        private static readonly Dictionary<string, Func<Pawn, Map, IntVec3, string?, OrderPlan>> Planners = new Dictionary<string, Func<Pawn, Map, IntVec3, string?, OrderPlan>>
        {
            ["move"] = PlanMove,
            ["attack"] = PlanAttack,
            ["rescue"] = PlanRescue,
            ["tend"] = PlanTend,
            ["tame"] = PlanTame,
            ["equip"] = PlanEquip,
            ["haul"] = PlanHaul,
        };

        public static ToolResult Order(Json arguments)
        {
            OrderAction action = OrderActions.Named(arguments.TextOrNull("action")!);
            string? target = arguments.TextOrNull("target");
            Refusal? badTarget = OrderRules.CheckTarget(action, arguments.Has("x"), arguments.Has("z"), target != null);
            if (badTarget != null)
            {
                return ToolResult.Refused(badTarget);
            }
            string wanted = arguments.TextOrNull("pawn")!;
            Pawn? orderer = PawnLookup.Colonist(wanted);
            if (orderer == null)
            {
                return ToolResult.Refused(PawnLookup.NoColonist(wanted));
            }
            Refusal? cannotAct = OrderRules.WhyCannotTakeOrder(action, ReadOrderer(orderer));
            if (cannotAct != null)
            {
                return ToolResult.Refused(cannotAct);
            }
            // Combat Extended patches LabelShort and reads the current job in
            // its postfix; job surgery below (ClearQueuedJobs) can leave the
            // pawn between jobs, where that getter throws. Capture the name
            // while the pawn's job state is untouched.
            string label = ReadOrderer(orderer).Name;
            Map map = orderer.Map;
            IntVec3 cell = arguments.Has("x") ? MapTools.CellArgument(arguments, "x", "z") : IntVec3.Invalid;
            if (cell.IsValid && !cell.InBounds(map))
            {
                return ToolResult.Refused(MapTools.OutsideMap(map, CellText(cell)));
            }

            OrderPlan plan = Planners[action.Name](orderer, map, cell, target);
            if (plan.Refusal != null)
            {
                return ToolResult.Refused(plan.Refusal);
            }
            JobSeen? jobBefore = ReadJob(orderer.CurJob);
            bool draftedBefore = orderer.Drafted;
            var done = new OrderDone
            {
                PawnId = Readers.PawnId(orderer),
                PawnName = label,
                Action = action.Name,
                Message = plan.Message,
                JobBefore = jobBefore,
                JobAfter = jobBefore,
                DraftedBefore = draftedBefore,
                DraftedAfter = draftedBefore,
            };
            if (plan.Job == null)
            {
                done.Changed = plan.Instantly;
                done.Message = plan.Message;
                return ToolResult.Done(OrderRules.Reply(done));
            }
            if (orderer.CurJob != null && orderer.CurJob.JobIsSameAs(orderer, plan.Job))
            {
                done.Message = label + " already does " + plan.Job.def.defName + " on the same target. Nothing was sent.";
                return ToolResult.Done(OrderRules.Reply(done));
            }

            if (action.DraftsPawn)
            {
                orderer.drafter.Drafted = true;
            }
            string? refusedAfterDraft = plan.ReasonAfterDraft?.Invoke();
            if (refusedAfterDraft != null)
            {
                UndoDraft(orderer, action, draftedBefore);
                return ToolResult.Refused(OrderRules.GameRefusedAfterDraft(refusedAfterDraft, jobBefore, ReadJob(orderer.CurJob), orderer.Drafted));
            }
            bool allowedThing = false;
            if (plan.ThingToAllow != null && plan.ThingToAllow.Spawned && plan.ThingToAllow.IsForbidden(Faction.OfPlayer))
            {
                plan.ThingToAllow.SetForbidden(false, warnOnFail: false);
                allowedThing = true;
            }
            orderer.jobs.TryTakeOrderedJob(plan.Job, JobTag.Misc);
            if (orderer.CurJob != plan.Job)
            {
                orderer.jobs.ClearQueuedJobs();
                if (allowedThing)
                {
                    plan.ThingToAllow!.SetForbidden(true, warnOnFail: false);
                }
                UndoDraft(orderer, action, draftedBefore);
                return ToolResult.Refused(OrderRules.JobNotTaken(label, plan.Job.def.defName, jobBefore, ReadJob(orderer.CurJob), orderer.Drafted));
            }

            done.Changed = true;
            done.JobAfter = ReadJob(orderer.CurJob);
            done.DraftedAfter = orderer.Drafted;
            if (allowedThing)
            {
                done.Message += " " + plan.ThingToAllow!.LabelShort + " was forbidden and is now allowed.";
            }
            if (action.Name == "move")
            {
                AddPlannedRoute(done, orderer, map, plan.Job.targetA.Cell);
            }
            return ToolResult.Done(OrderRules.Reply(done));
        }

        private static OrdererSeen ReadOrderer(Pawn pawn)
        {
            return new OrdererSeen
            {
                Name = pawn.LabelShort,
                Spawned = pawn.Spawned,
                Downed = pawn.Downed,
                MentalState = pawn.InMentalState ? pawn.MentalStateDef.label : null,
                CanMove = pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving),
                CanManipulate = pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation),
                CanBeDrafted = pawn.drafter != null,
            };
        }

        private static JobSeen? ReadJob(Job? job)
        {
            if (job == null)
            {
                return null;
            }
            return JobTargets.Read(job.def.defName, ReadTarget(job.targetA), ReadTarget(job.targetB));
        }

        private static JobTargetSeen ReadTarget(LocalTargetInfo target)
        {
            // target.Cell asks PositionHeld, which throws on things held in
            // comp containers (Combat Extended inventory packs); their id is
            // answer enough
            bool hasCell = target.Thing == null || target.Thing.Spawned;
            return new JobTargetSeen
            {
                ThingId = target.Thing?.ThingID,
                Cell = hasCell && target.IsValid ? new Cell(target.Cell.x, target.Cell.z) : (Cell?)null,
            };
        }

        private static void UndoDraft(Pawn orderer, OrderAction action, bool draftedBefore)
        {
            if (action.DraftsPawn && !draftedBefore)
            {
                orderer.drafter.Drafted = false;
            }
        }

        private static void AddPlannedRoute(OrderDone done, Pawn orderer, Map map, IntVec3 destination)
        {
            using (PawnPath path = map.pathFinder.FindPathNow(orderer.Position, destination, orderer))
            {
                List<Cell> cells = path.Found ? MapTools.CellsFromStartToEnd(path, path.NodesReversed.Count) : new List<Cell>();
                List<TrapOnRoute> traps = Routes.TrapsOnRoute(cells, new Cell(orderer.Position.x, orderer.Position.z), MapTools.TrapIdsOnCells(map, cells));
                done.PlannedPath = cells;
                done.TrapsOnPath = traps;
                if (traps.Count > 0)
                {
                    done.Message += " The planned route crosses " + traps.Count + " trap(s): " + string.Join(", ", traps.Select(trap => "(" + trap.X + ", " + trap.Z + ")")) + ".";
                }
            }
        }

        private static OrderPlan PlanMove(Pawn orderer, Map map, IntVec3 cell, string? target)
        {
            string name = orderer.LabelShort;
            IntVec3 standableCell = CellFinder.StandableCellNear(cell, map, StandableSearchRadius);
            if (!standableCell.IsValid)
            {
                return OrderPlan.Refuse(RefusalCode.NotNow, "No cell to stand on within 3 cells of " + CellText(cell) + ".", "Pick an open cell; map_grid shows walls as # and rock as %.");
            }
            if (!orderer.CanReach(standableCell, PathEndMode.OnCell, Danger.Deadly))
            {
                return OrderPlan.Refuse(RefusalCode.NotNow, name + " has no path to " + CellText(cell) + ".", "find_path shows what blocks the way.");
            }
            IntVec3 destination = RCellFinder.BestOrderedGotoDestNear(standableCell, orderer);
            if (!destination.IsValid)
            {
                return OrderPlan.Refuse(RefusalCode.NotNow, "No free cell for " + name + " to stand on near " + CellText(cell) + ".", "Pick a cell with more room around it.");
            }
            if (orderer.Position == destination)
            {
                return OrderPlan.AlreadyDone(name + " is already at " + CellText(destination) + ".");
            }
            return OrderPlan.Take(JobMaker.MakeJob(JobDefOf.Goto, destination), name + " is walking to " + CellText(destination) + ".");
        }

        private static OrderPlan PlanAttack(Pawn orderer, Map map, IntVec3 cell, string? target)
        {
            Thing? victim;
            if (target != null)
            {
                victim = PawnLookup.OnMap(map, target);
                if (victim == null)
                {
                    return new OrderPlan { Refusal = PawnLookup.NoPawnOnMap(target) };
                }
                if (!CanBeAttackedByOrder(victim))
                {
                    return OrderPlan.Refuse(RefusalCode.NotNow, victim.LabelShort + " is not hostile, so the game offers no attack order on them.", "Attack a hostile pawn, or a building on a cell.");
                }
            }
            else
            {
                victim = cell.GetThingList(map).FirstOrDefault(CanBeAttackedByOrder);
                if (victim == null)
                {
                    return OrderPlan.Refuse(RefusalCode.NotFound, "Nothing hostile or attackable on " + CellText(cell) + ".", "map_grid lists the hostile pawns and their cells.");
                }
            }
            Thing chosenVictim = victim;
            string name = orderer.LabelShort;
            Job job;
            string message;
            if (FloatMenuUtility.UseRangedAttack(orderer))
            {
                job = JobMaker.MakeJob(JobDefOf.AttackStatic, chosenVictim);
                message = name + " is shooting at " + chosenVictim.LabelShort + " with " + orderer.equipment.Primary.LabelShort + ".";
            }
            else
            {
                job = JobMaker.MakeJob(JobDefOf.AttackMelee, chosenVictim);
                job.killIncappedTarget = chosenVictim is Pawn downedVictim && downedVictim.Downed;
                message = name + " is attacking " + chosenVictim.LabelShort + " in melee.";
            }
            OrderPlan plan = OrderPlan.Take(job, message);
            plan.ReasonAfterDraft = () =>
            {
                Action? attack = FloatMenuUtility.GetAttackAction(orderer, chosenVictim, out string reason);
                return attack != null ? null : name + " cannot attack " + chosenVictim.LabelShort + ": " + (reason.NullOrEmpty() ? "the game gave no reason" : reason);
            };
            return plan;
        }

        private static bool CanBeAttackedByOrder(Thing thing)
        {
            if (thing.def.noRightClickDraftAttack && thing.HostileTo(Faction.OfPlayer))
            {
                return false;
            }
            if (thing.def.IsNonDeconstructibleAttackableBuilding)
            {
                return true;
            }
            if (thing.def.building != null && thing.def.building.quickTargetable)
            {
                return true;
            }
            if (!thing.def.destroyable)
            {
                return false;
            }
            if (thing.HostileTo(Faction.OfPlayer))
            {
                return true;
            }
            return thing is Pawn pawn && pawn.NonHumanlikeOrWildMan();
        }

        private static OrderPlan PlanRescue(Pawn orderer, Map map, IntVec3 cell, string? target)
        {
            Pawn? patient = TargetPawn(map, cell, target, out OrderPlan? missing);
            if (patient == null)
            {
                return missing!;
            }
            string name = orderer.LabelShort;
            string patientName = patient.LabelShort;
            string? why = null;
            if (patient == orderer)
            {
                why = name + " cannot rescue themselves.";
            }
            else if (!patient.Downed)
            {
                why = patientName + " is not downed, so there is nobody to rescue.";
            }
            else if (patient.InBed())
            {
                why = patientName + " is already in a bed.";
            }
            else if (patient.Faction != null && patient.Faction.HostileTo(Faction.OfPlayer))
            {
                why = patientName + " is hostile. That is a capture, not a rescue.";
            }
            else if (patient.playerSettings != null && patient.playerSettings.medCare == MedicalCareCategory.NoCare)
            {
                why = patientName + " has medical care set to no care.";
            }
            else if (!HealthAIUtility.CanRescueNow(orderer, patient, forced: true))
            {
                why = name + " cannot rescue " + patientName + " now: no path, someone else has reserved them, or they are in a mental state.";
            }
            if (why != null)
            {
                return OrderPlan.Refuse(RefusalCode.NotNow, why, "Check the patient with pawn or map_grid.");
            }
            Building_Bed? bed = RestUtility.FindBedFor(patient, orderer, checkSocialProperness: false)
                ?? RestUtility.FindBedFor(patient, orderer, checkSocialProperness: false, ignoreOtherReservations: true);
            if (bed == null)
            {
                return OrderPlan.Refuse(RefusalCode.NotNow, "No free bed for " + patientName + ".", "Build a bed, or order tend to treat " + patientName + " where they lie.");
            }
            Job job = JobMaker.MakeJob(JobDefOf.Rescue, patient, bed);
            job.count = 1;
            return OrderPlan.Take(job, name + " is carrying " + patientName + " to the " + bed.LabelShort + " at " + CellText(bed.Position) + ".");
        }

        private static OrderPlan PlanTame(Pawn orderer, Map map, IntVec3 cell, string? target)
        {
            Pawn? animal = TargetPawn(map, cell, target, out OrderPlan? missing);
            if (animal == null)
            {
                return missing!;
            }
            string name = animal.LabelShort;
            if (animal.Faction != null || !animal.RaceProps.Animal)
            {
                return OrderPlan.Refuse(RefusalCode.NotNow, name + " is not a wild animal.", "Only wild animals can be tamed.");
            }
            if (orderer.WorkTypeIsDisabled(WorkTypeDefOf.Handling))
            {
                return OrderPlan.Refuse(RefusalCode.NotNow, orderer.LabelShort + " is incapable of handling.", "Pick a colonist who can handle animals.");
            }
            Job job = JobMaker.MakeJob(JobDefOf.Tame, animal);
            return OrderPlan.Take(job, orderer.LabelShort + " is taming " + name + ".");
        }

        private static OrderPlan PlanTend(Pawn orderer, Map map, IntVec3 cell, string? target)
        {
            Pawn? patient = TargetPawn(map, cell, target, out OrderPlan? missing);
            if (patient == null)
            {
                return missing!;
            }
            string name = orderer.LabelShort;
            string patientName = patient.LabelShort;
            string? why = null;
            if (!patient.health.HasHediffsNeedingTend())
            {
                why = patientName + " has nothing that needs tending.";
            }
            else if (orderer.WorkTypeIsDisabled(WorkTypeDefOf.Doctor))
            {
                why = name + " is incapable of doctoring.";
            }
            else if (patient == orderer && orderer.playerSettings != null && !orderer.playerSettings.selfTend)
            {
                why = "Self-tend is off for " + name + ". Turn it on with set_pawn selfTend.";
            }
            else if (patient != orderer && !orderer.CanReach(patient, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                why = name + " has no path to " + patientName + ".";
            }
            else if (patient.InAggroMentalState && !patient.health.hediffSet.HasHediff(HediffDefOf.Scaria))
            {
                why = patientName + " is in an aggressive mental state.";
            }
            else if (!orderer.CanReserve(patient))
            {
                why = "Someone else is already busy with " + patientName + ".";
            }
            if (why != null)
            {
                return OrderPlan.Refuse(RefusalCode.NotNow, why, "Pick another doctor, or wait.");
            }
            Thing? medicine = HealthAIUtility.FindBestMedicine(orderer, patient, onlyUseInventory: orderer.Drafted);
            Job job;
            if (medicine != null && medicine.SpawnedParentOrMe != medicine)
            {
                job = JobMaker.MakeJob(JobDefOf.TendPatient, patient, medicine, medicine.SpawnedParentOrMe);
            }
            else if (medicine != null)
            {
                job = JobMaker.MakeJob(JobDefOf.TendPatient, patient, medicine);
            }
            else
            {
                job = JobMaker.MakeJob(JobDefOf.TendPatient, patient);
            }
            if (orderer.Drafted)
            {
                job.count = 1;
                job.draftedTend = true;
            }
            string medicineText = medicine == null ? "without medicine" : "with " + medicine.def.label;
            return OrderPlan.Take(job, name + " is tending " + patientName + " " + medicineText + ".");
        }

        private static OrderPlan PlanEquip(Pawn orderer, Map map, IntVec3 cell, string? target)
        {
            Thing? gear = cell.GetThingList(map).FirstOrDefault(thing => thing.HasComp<CompEquippable>());
            if (gear == null)
            {
                // Combat Extended parks the hunter's weapon in inventory packs
                // across caravan trips, where the vanilla hunt workgiver never
                // looks. Equipping from a pack is an immediate swap, not a job:
                // a job targeting an unspawned thing errors instantly.
                gear = orderer.inventory?.innerContainer.FirstOrDefault(thing => thing.HasComp<CompEquippable>());
                if (gear is ThingWithComps packGear && orderer.inventory != null)
                {
                    orderer.inventory.innerContainer.Remove(packGear);
                    orderer.equipment.AddEquipment(packGear);
                    if (orderer.equipment.Primary != packGear)
                    {
                        return OrderPlan.Refuse(RefusalCode.InternalError, "The pack weapon did not reach the equipment slot.", "Check the game log, then call again.");
                    }
                    return new OrderPlan { Message = orderer.LabelShort + " equipped " + packGear.LabelShort + " from the pack.", Instantly = true };
                }
            }
            if (gear == null)
            {
                return OrderPlan.Refuse(RefusalCode.NotFound, "No weapon or equipment on " + CellText(cell) + ".", "find_things kind item lists items and their cells.");
            }
            string name = orderer.LabelShort;
            string gearName = gear.LabelShort;
            string? why = null;
            if (gear.def.IsWeapon && orderer.WorkTagIsDisabled(WorkTags.Violent))
            {
                why = name + " is incapable of violence and cannot equip " + gearName + ".";
            }
            else if (gear.def.IsRangedWeapon && orderer.WorkTagIsDisabled(WorkTags.Shooting))
            {
                why = name + " is incapable of shooting and cannot equip " + gearName + ".";
            }
            else if (gear.Spawned && !orderer.CanReach(gear, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                why = name + " has no path to " + gearName + ".";
            }
            else if (gear.IsBurning())
            {
                why = gearName + " is burning.";
            }
            else if (EquipmentUtility.AlreadyBondedToWeapon(gear, orderer))
            {
                why = name + " is already bonded to another persona weapon.";
            }
            else if (!EquipmentUtility.GetPersonaWeaponConfirmationText(gear, orderer).NullOrEmpty())
            {
                why = gearName + " is a persona weapon and would bond to " + name + ". Equip it in the game to confirm.";
            }
            if (why != null)
            {
                return OrderPlan.Refuse(RefusalCode.NotNow, why, "Pick another colonist or weapon.");
            }
            if (!EquipmentUtility.CanEquip(gear, orderer, out string cannotEquipReason, checkBonded: false))
            {
                return OrderPlan.Refuse(RefusalCode.RefusedByGame, name + " cannot equip " + gearName + ": " + cannotEquipReason, "Pick another colonist or weapon.");
            }
            string message = name + " is going to equip " + gearName + ".";
            if (gear.def.IsRangedWeapon && orderer.story != null && orderer.story.traits.HasTrait(TraitDefOf.Brawler))
            {
                message += " " + name + " is a brawler and will lose mood carrying a ranged weapon.";
            }
            OrderPlan plan = OrderPlan.Take(JobMaker.MakeJob(JobDefOf.Equip, gear), message);
            // gear from a pack is not spawned, and the forbid checks crash on
            // unspawned things; ground loot is the only case needing this
            plan.ThingToAllow = gear.Spawned ? gear : null;
            return plan;
        }

        private static OrderPlan PlanHaul(Pawn orderer, Map map, IntVec3 cell, string? target)
        {
            Thing? item = cell.GetThingList(map).FirstOrDefault(thing => thing.def.EverHaulable);
            if (item == null)
            {
                return OrderPlan.Refuse(RefusalCode.NotFound, "No item that can be hauled on " + CellText(cell) + ".", "find_things kind item lists items and their cells.");
            }
            string name = orderer.LabelShort;
            string? why = null;
            if (!orderer.CanReach(item, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                why = name + " has no path to " + item.LabelShort + ".";
            }
            else if (item.IsBurning())
            {
                why = item.LabelShort + " is burning.";
            }
            else if (!orderer.CanReserve(item))
            {
                why = "Someone else has reserved " + item.LabelShort + ".";
            }
            if (why != null)
            {
                return OrderPlan.Refuse(RefusalCode.NotNow, why, "Pick another colonist or item.");
            }
            Job? job = HaulAIUtility.HaulToStorageJob(orderer, item, forced: true);
            if (job == null)
            {
                return OrderPlan.Refuse(RefusalCode.NotNow, "No stockpile accepts " + item.LabelShort + " or has room for it.", "Make a stockpile that allows this item.");
            }
            OrderPlan plan = OrderPlan.Take(job, name + " is hauling " + item.LabelShort + " to " + CellText(job.targetB.Cell) + ".");
            plan.ThingToAllow = item;
            return plan;
        }

        private static Pawn? TargetPawn(Map map, IntVec3 cell, string? target, out OrderPlan? missing)
        {
            missing = null;
            if (target != null)
            {
                Pawn? named = PawnLookup.OnMap(map, target);
                if (named == null)
                {
                    missing = new OrderPlan { Refusal = PawnLookup.NoPawnOnMap(target) };
                }
                return named;
            }
            Pawn? onCell = cell.GetFirstPawn(map);
            if (onCell == null)
            {
                missing = OrderPlan.Refuse(RefusalCode.NotFound, "No pawn on " + CellText(cell) + ".", "map_grid lists every pawn and its cell.");
            }
            return onCell;
        }

        private static string CellText(IntVec3 cell) => "(" + cell.x + ", " + cell.z + ")";
    }
}
