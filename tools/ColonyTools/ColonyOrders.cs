using System;
using System.Collections.Generic;
using System.Linq;
using RimBridgeServer.Sdk;
using RimWorld;
using Verse;
using Verse.AI;

namespace ColonyTools
{
    public class ColonyOrderTools
    {
        private const float StandableSearchRadius = 2.9f;
        private const int NoCell = -1;

        private sealed class OrderTarget
        {
            public Map Map;
            public IntVec3 Cell;
            public string Name;

            public bool HasCell => Cell.IsValid;
            public bool HasName => !string.IsNullOrWhiteSpace(Name);
            public string CellText => $"({Cell.x}, {Cell.z})";
        }

        private sealed class PlannedJob
        {
            public Job Job;
            public string Failure;
            public string Note;

            public static PlannedJob Refuse(string reason) => new PlannedJob { Failure = reason };
            public static PlannedJob Take(Job job, string note) => new PlannedJob { Job = job, Note = note };
            public static PlannedJob AlreadyDone(string note) => new PlannedJob { Note = note };
        }

        private sealed class OrderAction
        {
            public bool DraftsPawn;
            public bool NeedsHands;
            public Func<Pawn, OrderTarget, PlannedJob> Plan;
        }

        private static readonly Dictionary<string, OrderAction> OrderActions = new Dictionary<string, OrderAction>(StringComparer.OrdinalIgnoreCase)
        {
            ["move"] = new OrderAction { DraftsPawn = true, Plan = PlanMove },
            ["attack"] = new OrderAction { DraftsPawn = true, Plan = PlanAttack },
            ["rescue"] = new OrderAction { NeedsHands = true, Plan = PlanRescue },
            ["tend"] = new OrderAction { NeedsHands = true, Plan = PlanTend },
            ["equip"] = new OrderAction { NeedsHands = true, Plan = PlanEquip },
            ["haul"] = new OrderAction { NeedsHands = true, Plan = PlanHaul },
        };

        private static readonly Dictionary<string, string> RepeatModeDefNamesByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["forever"] = "Forever",
            ["count"] = "RepeatCount",
            ["untilYouHave"] = "TargetCount",
        };

        [Tool(
            "colony/order",
            Description = "Give one colonist a direct order, the same job the game's right-click menu would create, without clicking. Actions: move (to a cell), attack (a hostile pawn by name or the thing on a cell; ranged if the pawn holds a gun, else melee), rescue (carry a downed pawn by name to a bed), tend (treat a pawn by name with the best medicine the game would pick, or none), equip (the weapon on a cell), haul (the item on a cell to the best stockpile). move and attack draft the pawn; the others keep the drafted state as it is.",
            ResultDescription = "Returns success, message, pawn, action, job (the pawn's current job def read back from the game) and drafted. success is true only when the pawn's current job is the job that was ordered, or when nothing was left to do.")]
        public static object Order(
            [ToolParameter(Description = "Colonist who takes the order.", Required = true)] string pawn,
            [ToolParameter(Description = "move, attack, rescue, tend, equip or haul.", Required = true)] string action,
            [ToolParameter(Description = "Target cell x. Leave at -1 when the target is given by name.", DefaultValue = NoCell)] int targetX = NoCell,
            [ToolParameter(Description = "Target cell z. Leave at -1 when the target is given by name.", DefaultValue = NoCell)] int targetZ = NoCell,
            [ToolParameter(Description = "Target pawn name, for attack, rescue and tend. Overrides the cell.", DefaultValue = "")] string targetName = "")
        {
            if (Current.Game == null)
                return Failure("No game is loaded.");

            var orderer = FindColonist(pawn);
            if (orderer == null)
                return UnknownPawn(pawn);

            var actionName = action?.Trim() ?? "";
            if (!OrderActions.TryGetValue(actionName, out var orderAction))
                return Failure($"Unknown action '{action}'. Actions: {string.Join(", ", OrderActions.Keys)}.");
            actionName = actionName.ToLowerInvariant();

            var refusal = ReasonPawnCannotTakeOrder(orderer, orderAction);
            if (refusal != null)
                return OrderReply(false, refusal, orderer, actionName);

            var target = new OrderTarget { Map = orderer.Map, Cell = IntVec3.Invalid, Name = targetName };
            if (targetX != NoCell || targetZ != NoCell)
            {
                target.Cell = new IntVec3(targetX, 0, targetZ);
                if (!target.Cell.InBounds(target.Map))
                    return OrderReply(false, $"Cell {target.CellText} is outside the map, which is {target.Map.Size.x} by {target.Map.Size.z} cells.", orderer, actionName);
            }

            var wasDrafted = orderer.Drafted;
            if (orderAction.DraftsPawn)
                orderer.drafter.Drafted = true;

            var plan = orderAction.Plan(orderer, target);
            if (plan.Failure != null)
            {
                if (orderAction.DraftsPawn && !wasDrafted)
                    orderer.drafter.Drafted = false;
                return OrderReply(false, plan.Failure, orderer, actionName);
            }
            if (plan.Job == null)
                return OrderReply(true, plan.Note, orderer, actionName);

            orderer.jobs.TryTakeOrderedJob(plan.Job, JobTag.Misc);
            if (orderer.CurJob != plan.Job)
                return OrderReply(false, $"{orderer.LabelShort} did not start {plan.Job.def.defName}. The current job is {orderer.CurJobDef?.defName ?? "none"}.", orderer, actionName);

            return OrderReply(true, plan.Note, orderer, actionName);
        }

        private static string ReasonPawnCannotTakeOrder(Pawn orderer, OrderAction orderAction)
        {
            var name = orderer.LabelShort;
            if (!orderer.Spawned)
                return $"{name} is not on a map (in a caravan, or being carried).";
            if (orderer.Downed)
                return $"{name} is downed and cannot act.";
            if (orderer.InMentalState)
                return $"{name} is in a mental break ({orderer.MentalStateDef.label}) and takes no orders.";
            if (!orderer.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
                return $"{name} cannot move.";
            if (orderAction.NeedsHands && !orderer.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
                return $"{name} cannot use their hands (no manipulation).";
            if (orderAction.DraftsPawn && orderer.drafter == null)
                return $"{name} cannot be drafted.";
            return null;
        }

        private static object OrderReply(bool success, string message, Pawn orderer, string actionName)
        {
            return new
            {
                success,
                message,
                pawn = orderer.LabelShort,
                action = actionName,
                job = orderer.CurJobDef?.defName,
                drafted = orderer.Drafted
            };
        }

        private static PlannedJob PlanMove(Pawn orderer, OrderTarget target)
        {
            if (!target.HasCell)
                return PlannedJob.Refuse("move needs targetX and targetZ.");

            var standableCell = CellFinder.StandableCellNear(target.Cell, target.Map, StandableSearchRadius);
            if (!standableCell.IsValid)
                return PlannedJob.Refuse($"No cell to stand on within 3 cells of {target.CellText}.");
            if (!orderer.CanReach(standableCell, PathEndMode.OnCell, Danger.Deadly))
                return PlannedJob.Refuse($"{orderer.LabelShort} has no path to {target.CellText}.");

            var destination = RCellFinder.BestOrderedGotoDestNear(standableCell, orderer);
            if (!destination.IsValid)
                return PlannedJob.Refuse($"No free cell for {orderer.LabelShort} to stand on near {target.CellText}.");
            if (orderer.Position == destination)
                return PlannedJob.AlreadyDone($"{orderer.LabelShort} is already at ({destination.x}, {destination.z}).");

            return PlannedJob.Take(JobMaker.MakeJob(JobDefOf.Goto, destination), $"{orderer.LabelShort} is walking to ({destination.x}, {destination.z}).");
        }

        private static PlannedJob PlanAttack(Pawn orderer, OrderTarget target)
        {
            Thing victim;
            if (target.HasName)
            {
                victim = FindPawnOnMap(target.Map, target.Name);
                if (victim == null)
                    return PlannedJob.Refuse($"No pawn named '{target.Name}' on the map.");
                if (!CanBeAttackedByOrder(victim))
                    return PlannedJob.Refuse($"{victim.LabelShort} is not hostile, so the game offers no attack order on them.");
            }
            else if (target.HasCell)
            {
                victim = target.Cell.GetThingList(target.Map).FirstOrDefault(CanBeAttackedByOrder);
                if (victim == null)
                    return PlannedJob.Refuse($"Nothing hostile or attackable on {target.CellText}.");
            }
            else
            {
                return PlannedJob.Refuse("attack needs targetName or targetX and targetZ.");
            }

            var attack = FloatMenuUtility.GetAttackAction(orderer, victim, out var reason);
            if (attack == null)
                return PlannedJob.Refuse($"{orderer.LabelShort} cannot attack {victim.LabelShort}: {reason}");

            if (FloatMenuUtility.UseRangedAttack(orderer))
                return PlannedJob.Take(JobMaker.MakeJob(JobDefOf.AttackStatic, victim), $"{orderer.LabelShort} is shooting at {victim.LabelShort} with {orderer.equipment.Primary.LabelShort}.");

            var meleeJob = JobMaker.MakeJob(JobDefOf.AttackMelee, victim);
            meleeJob.killIncappedTarget = victim is Pawn downedVictim && downedVictim.Downed;
            return PlannedJob.Take(meleeJob, $"{orderer.LabelShort} is attacking {victim.LabelShort} in melee.");
        }

        private static bool CanBeAttackedByOrder(Thing thing)
        {
            if (thing.def.noRightClickDraftAttack && thing.HostileTo(Faction.OfPlayer))
                return false;
            if (thing.def.IsNonDeconstructibleAttackableBuilding)
                return true;
            if (thing.def.building != null && thing.def.building.quickTargetable)
                return true;
            if (!thing.def.destroyable)
                return false;
            if (thing.HostileTo(Faction.OfPlayer))
                return true;
            return thing is Pawn pawn && pawn.NonHumanlikeOrWildMan();
        }

        private static PlannedJob PlanRescue(Pawn orderer, OrderTarget target)
        {
            var patient = TargetPawn(target, out var missing);
            if (patient == null)
                return PlannedJob.Refuse(missing);
            if (patient == orderer)
                return PlannedJob.Refuse($"{orderer.LabelShort} cannot rescue themselves.");
            if (!patient.Downed)
                return PlannedJob.Refuse($"{patient.LabelShort} is not downed, so there is nobody to rescue.");
            if (patient.InBed())
                return PlannedJob.Refuse($"{patient.LabelShort} is already in a bed.");
            if (patient.Faction != null && patient.Faction.HostileTo(Faction.OfPlayer))
                return PlannedJob.Refuse($"{patient.LabelShort} is hostile. That is a capture, not a rescue.");
            if (patient.playerSettings != null && patient.playerSettings.medCare == MedicalCareCategory.NoCare)
                return PlannedJob.Refuse($"{patient.LabelShort} has medical care set to no care.");
            if (!HealthAIUtility.CanRescueNow(orderer, patient, forced: true))
                return PlannedJob.Refuse($"{orderer.LabelShort} cannot rescue {patient.LabelShort} now: no path, someone else has reserved them, or they are in a mental state.");

            var bed = RestUtility.FindBedFor(patient, orderer, checkSocialProperness: false)
                ?? RestUtility.FindBedFor(patient, orderer, checkSocialProperness: false, ignoreOtherReservations: true);
            if (bed == null)
                return PlannedJob.Refuse($"No free bed for {patient.LabelShort}. Build a bed, or order tend to treat {patient.LabelShort} where they lie.");

            var job = JobMaker.MakeJob(JobDefOf.Rescue, patient, bed);
            job.count = 1;
            return PlannedJob.Take(job, $"{orderer.LabelShort} is carrying {patient.LabelShort} to the {bed.LabelShort} at ({bed.Position.x}, {bed.Position.z}).");
        }

        private static PlannedJob PlanTend(Pawn orderer, OrderTarget target)
        {
            var patient = TargetPawn(target, out var missing);
            if (patient == null)
                return PlannedJob.Refuse(missing);
            if (!patient.health.HasHediffsNeedingTend())
                return PlannedJob.Refuse($"{patient.LabelShort} has nothing that needs tending.");
            if (orderer.WorkTypeIsDisabled(WorkTypeDefOf.Doctor))
                return PlannedJob.Refuse($"{orderer.LabelShort} is incapable of doctoring.");
            if (patient == orderer && orderer.playerSettings != null && !orderer.playerSettings.selfTend)
                return PlannedJob.Refuse($"Self-tend is off for {orderer.LabelShort}.");
            if (patient != orderer && !orderer.CanReach(patient, PathEndMode.ClosestTouch, Danger.Deadly))
                return PlannedJob.Refuse($"{orderer.LabelShort} has no path to {patient.LabelShort}.");
            if (patient.InAggroMentalState && !patient.health.hediffSet.HasHediff(HediffDefOf.Scaria))
                return PlannedJob.Refuse($"{patient.LabelShort} is in an aggressive mental state.");
            if (!orderer.CanReserve(patient))
                return PlannedJob.Refuse($"Someone else is already busy with {patient.LabelShort}.");

            var medicine = HealthAIUtility.FindBestMedicine(orderer, patient, onlyUseInventory: orderer.Drafted);
            Job job;
            if (medicine != null && medicine.SpawnedParentOrMe != medicine)
                job = JobMaker.MakeJob(JobDefOf.TendPatient, patient, medicine, medicine.SpawnedParentOrMe);
            else if (medicine != null)
                job = JobMaker.MakeJob(JobDefOf.TendPatient, patient, medicine);
            else
                job = JobMaker.MakeJob(JobDefOf.TendPatient, patient);

            if (orderer.Drafted)
            {
                job.count = 1;
                job.draftedTend = true;
            }

            var medicineText = medicine == null ? "without medicine" : $"with {medicine.def.label}";
            return PlannedJob.Take(job, $"{orderer.LabelShort} is tending {patient.LabelShort} {medicineText}.");
        }

        private static PlannedJob PlanEquip(Pawn orderer, OrderTarget target)
        {
            if (!target.HasCell)
                return PlannedJob.Refuse("equip needs targetX and targetZ of the weapon.");

            var gear = target.Cell.GetThingList(target.Map).FirstOrDefault(thing => thing.HasComp<CompEquippable>());
            if (gear == null)
                return PlannedJob.Refuse($"No weapon or equipment on {target.CellText}.");

            var name = orderer.LabelShort;
            var gearName = gear.LabelShort;
            if (gear.def.IsWeapon && orderer.WorkTagIsDisabled(WorkTags.Violent))
                return PlannedJob.Refuse($"{name} is incapable of violence and cannot equip {gearName}.");
            if (gear.def.IsRangedWeapon && orderer.WorkTagIsDisabled(WorkTags.Shooting))
                return PlannedJob.Refuse($"{name} is incapable of shooting and cannot equip {gearName}.");
            if (!orderer.CanReach(gear, PathEndMode.ClosestTouch, Danger.Deadly))
                return PlannedJob.Refuse($"{name} has no path to {gearName}.");
            if (gear.IsBurning())
                return PlannedJob.Refuse($"{gearName} is burning.");
            if (!EquipmentUtility.CanEquip(gear, orderer, out var cannotEquipReason, checkBonded: false))
                return PlannedJob.Refuse($"{name} cannot equip {gearName}: {cannotEquipReason}");
            if (EquipmentUtility.AlreadyBondedToWeapon(gear, orderer))
                return PlannedJob.Refuse($"{name} is already bonded to another persona weapon.");
            var personaWarning = EquipmentUtility.GetPersonaWeaponConfirmationText(gear, orderer);
            if (!personaWarning.NullOrEmpty())
                return PlannedJob.Refuse($"{gearName} is a persona weapon and would bond to {name}. Equip it in the game to confirm.");

            gear.SetForbidden(false, warnOnFail: false);
            var note = $"{name} is going to equip {gearName}.";
            if (gear.def.IsRangedWeapon && orderer.story != null && orderer.story.traits.HasTrait(TraitDefOf.Brawler))
                note += $" {name} is a brawler and will lose mood carrying a ranged weapon.";
            return PlannedJob.Take(JobMaker.MakeJob(JobDefOf.Equip, gear), note);
        }

        private static PlannedJob PlanHaul(Pawn orderer, OrderTarget target)
        {
            if (!target.HasCell)
                return PlannedJob.Refuse("haul needs targetX and targetZ of the item.");

            var item = target.Cell.GetThingList(target.Map).FirstOrDefault(thing => thing.def.EverHaulable);
            if (item == null)
                return PlannedJob.Refuse($"No item that can be hauled on {target.CellText}.");

            var name = orderer.LabelShort;
            if (!orderer.CanReach(item, PathEndMode.ClosestTouch, Danger.Deadly))
                return PlannedJob.Refuse($"{name} has no path to {item.LabelShort}.");
            if (item.IsBurning())
                return PlannedJob.Refuse($"{item.LabelShort} is burning.");
            if (!orderer.CanReserve(item))
                return PlannedJob.Refuse($"Someone else has reserved {item.LabelShort}.");

            var job = HaulAIUtility.HaulToStorageJob(orderer, item, forced: true);
            if (job == null)
                return PlannedJob.Refuse($"No stockpile accepts {item.LabelShort} or has room for it.");

            var note = $"{name} is hauling {item.LabelShort} to ({job.targetB.Cell.x}, {job.targetB.Cell.z}).";
            if (item.IsForbidden(Faction.OfPlayer))
            {
                item.SetForbidden(false, warnOnFail: false);
                note += " The item was forbidden and is now allowed.";
            }
            return PlannedJob.Take(job, note);
        }

        private static Pawn TargetPawn(OrderTarget target, out string missing)
        {
            missing = null;
            Pawn found;
            if (target.HasName)
            {
                found = FindPawnOnMap(target.Map, target.Name);
                if (found == null)
                    missing = $"No pawn named '{target.Name}' on the map.";
                return found;
            }
            if (target.HasCell)
            {
                found = target.Cell.GetFirstPawn(target.Map);
                if (found == null)
                    missing = $"No pawn on {target.CellText}.";
                return found;
            }
            missing = "Name the target pawn with targetName, or give targetX and targetZ.";
            return null;
        }

        private static Pawn FindPawnOnMap(Map map, string name)
        {
            return map.mapPawns.AllPawnsSpawned.FirstOrDefault(pawn => NameMatches(pawn, name));
        }

        [Tool(
            "colony/list_bills",
            Description = "Read the bills of the workbench on a cell (any cell of a multi-cell bench, a butcher spot counts) and the recipes it offers now. Needs no selection and no open tab.",
            ResultDescription = "Returns success, message, building, bills (label, repeatMode forever|count|untilYouHave, count, suspended) and recipes (defName, label).")]
        public static object ListBills(
            [ToolParameter(Description = "Cell x of any cell the workbench covers.", Required = true)] int x,
            [ToolParameter(Description = "Cell z of any cell the workbench covers.", Required = true)] int z)
        {
            var workbench = FindBillGiverAt(x, z, out var failure);
            if (workbench == null)
                return Failure(failure);

            var billGiver = (IBillGiver)workbench;
            return new
            {
                success = true,
                message = $"{workbench.LabelCap} has {billGiver.BillStack.Count} bill(s).",
                building = workbench.LabelCap.ToString(),
                bills = billGiver.BillStack.Bills.Select(DescribeBill).ToList(),
                recipes = RecipesOfferedNow(workbench).Select(recipe => new { recipe.defName, label = recipe.LabelCap.ToString() }).ToList()
            };
        }

        [Tool(
            "colony/add_bill",
            Description = "Add a bill to the workbench on a cell, as the Bills tab's Add bill button does. Needs no selection and no open tab.",
            ResultDescription = "Returns success, message, building, bill (the new bill's label) and bills (labels on the stack afterwards). When the recipe is unknown, message lists the recipes the workbench offers.")]
        public static object AddBill(
            [ToolParameter(Description = "Cell x of any cell the workbench covers.", Required = true)] int x,
            [ToolParameter(Description = "Cell z of any cell the workbench covers.", Required = true)] int z,
            [ToolParameter(Description = "Recipe defName or label, any case, for example CookMealSimple or 'cook simple meal'.", Required = true)] string recipe,
            [ToolParameter(Description = "forever, count (make count items) or untilYouHave (keep count items in stock).", DefaultValue = "forever")] string repeatMode = "forever",
            [ToolParameter(Description = "How many, for count and untilYouHave.", DefaultValue = 0)] int count = 0)
        {
            var workbench = FindBillGiverAt(x, z, out var failure);
            if (workbench == null)
                return Failure(failure);

            var billGiver = (IBillGiver)workbench;
            var offered = RecipesOfferedNow(workbench);
            var chosenRecipe = offered.FirstOrDefault(candidate => SameText(candidate.defName, recipe) || SameText(candidate.label, recipe));
            if (chosenRecipe == null)
                return Failure($"{workbench.LabelCap} has no recipe '{recipe}'. It offers: {string.Join(", ", offered.Select(candidate => $"{candidate.LabelCap} ({candidate.defName})"))}.");

            if (!RepeatModeDefNamesByName.TryGetValue(repeatMode?.Trim() ?? "", out var chosenModeDefName))
                return Failure($"Unknown repeatMode '{repeatMode}'. Use {string.Join(", ", RepeatModeDefNamesByName.Keys)}.");
            var chosenMode = DefDatabase<BillRepeatModeDef>.GetNamed(chosenModeDefName);
            if (chosenMode != BillRepeatModeDefOf.Forever && count <= 0)
                return Failure($"repeatMode {repeatMode} needs a count above 0.");
            if (billGiver.BillStack.Count >= BillStack.MaxCount)
                return Failure($"{workbench.LabelCap} already has {BillStack.MaxCount} bills, the most the game allows.");

            var bill = chosenRecipe.MakeNewBill();
            if (bill is Bill_Production productionBill)
            {
                if (chosenMode == BillRepeatModeDefOf.TargetCount && !chosenRecipe.WorkerCounter.CanCountProducts(productionBill))
                    return Failure($"{chosenRecipe.LabelCap} cannot count its products, so untilYouHave does not work. Use forever or count.");
                productionBill.repeatMode = chosenMode;
                if (chosenMode == BillRepeatModeDefOf.RepeatCount)
                    productionBill.repeatCount = count;
                if (chosenMode == BillRepeatModeDefOf.TargetCount)
                    productionBill.targetCount = count;
            }
            billGiver.BillStack.AddBill(bill);

            var message = $"Added {bill.LabelCap} to {workbench.LabelCap}.";
            if (!workbench.Map.mapPawns.FreeColonists.Any(colonist => chosenRecipe.PawnSatisfiesSkillRequirements(colonist)))
                message += " No colonist has the skill this recipe needs, so nobody will work it yet.";

            return new
            {
                success = true,
                message,
                building = workbench.LabelCap.ToString(),
                bill = bill.LabelCap,
                bills = billGiver.BillStack.Bills.Select(stacked => stacked.LabelCap).ToList()
            };
        }

        private static Building FindBillGiverAt(int x, int z, out string failure)
        {
            failure = null;
            if (Current.Game == null)
            {
                failure = "No game is loaded.";
                return null;
            }
            var map = Find.CurrentMap;
            if (map == null)
            {
                failure = "No map is open.";
                return null;
            }
            var cell = new IntVec3(x, 0, z);
            if (!cell.InBounds(map))
            {
                failure = $"Cell ({x}, {z}) is outside the map, which is {map.Size.x} by {map.Size.z} cells.";
                return null;
            }

            var thingsOnCell = cell.GetThingList(map);
            var workbench = thingsOnCell.OfType<Building>().FirstOrDefault(building => building is IBillGiver);
            if (workbench == null)
            {
                var names = thingsOnCell.Select(thing => thing.LabelShort).ToList();
                failure = names.Count == 0
                    ? $"Cell ({x}, {z}) is empty. No workbench there."
                    : $"No workbench on ({x}, {z}). Things there: {string.Join(", ", names)}.";
            }
            return workbench;
        }

        private static List<RecipeDef> RecipesOfferedNow(Building workbench)
        {
            return workbench.def.AllRecipes.Where(recipe => recipe.AvailableNow && recipe.AvailableOnNow(workbench)).ToList();
        }

        private static object DescribeBill(Bill bill)
        {
            var productionBill = bill as Bill_Production;
            string repeatModeName = null;
            int? count = null;
            if (productionBill != null)
            {
                repeatModeName = RepeatModeDefNamesByName.First(entry => entry.Value == productionBill.repeatMode.defName).Key;
                if (productionBill.repeatMode == BillRepeatModeDefOf.RepeatCount)
                    count = productionBill.repeatCount;
                if (productionBill.repeatMode == BillRepeatModeDefOf.TargetCount)
                    count = productionBill.targetCount;
            }
            return new
            {
                label = bill.LabelCap,
                recipe = bill.recipe.defName,
                repeatMode = repeatModeName,
                count,
                suspended = bill.suspended
            };
        }

        [Tool(
            "colony/trader_stock",
            Description = "List what a trader on the map sells and buys, priced for this negotiator, without opening the trade window and without walking to the trader.",
            ResultDescription = "Returns success, message, trader, colonySilver, traderSilver and rows (label, defName, priceToBuy, priceToSell, traderCount, colonyCount).")]
        public static object TraderStock(
            [ToolParameter(Description = "Colonist who negotiates. Their social skill sets the prices.", Required = true)] string negotiator,
            [ToolParameter(Description = "Trader pawn name, or 'any' for the first trader on the map that will trade now.", DefaultValue = "any")] string trader = "any")
        {
            var traderPawn = OpenTradeSession(negotiator, trader, out var failure);
            if (traderPawn == null)
                return Failure(failure);

            try
            {
                var deal = TradeSession.deal;
                var rows = deal.AllTradeables
                    .Where(tradeable => !tradeable.IsCurrency && tradeable.TraderWillTrade)
                    .Select(tradeable => new
                    {
                        label = tradeable.LabelCap,
                        defName = tradeable.ThingDef?.defName,
                        priceToBuy = Math.Round(tradeable.GetPriceFor(TradeAction.PlayerBuys), 2),
                        priceToSell = Math.Round(tradeable.GetPriceFor(TradeAction.PlayerSells), 2),
                        traderCount = tradeable.CountHeldBy(Transactor.Trader),
                        colonyCount = tradeable.CountHeldBy(Transactor.Colony)
                    })
                    .ToList();
                return new
                {
                    success = true,
                    message = $"{traderPawn.LabelShort} ({traderPawn.TraderKind.label}) trades {rows.Count} kinds of goods.",
                    trader = traderPawn.LabelShort,
                    colonySilver = deal.CurrencyTradeable?.CountHeldBy(Transactor.Colony) ?? 0,
                    traderSilver = deal.CurrencyTradeable?.CountHeldBy(Transactor.Trader) ?? 0,
                    rows
                };
            }
            finally
            {
                TradeSession.Close();
            }
        }

        [Tool(
            "colony/trade",
            Description = "Buy or sell one kind of item with a trader on the map, as the trade window's Accept button does, without opening the window and without touching time. Positive quantity buys, negative sells.",
            ResultDescription = "Returns success, message, silverBefore, silverAfter (colony silver the trader can see), item and quantity.")]
        public static object Trade(
            [ToolParameter(Description = "Colonist who negotiates.", Required = true)] string negotiator,
            [ToolParameter(Description = "Item defName or label, any case, for example MedicineIndustrial or 'medicine'.", Required = true)] string item,
            [ToolParameter(Description = "How many. Positive buys, negative sells.", Required = true)] int quantity,
            [ToolParameter(Description = "Trader pawn name, or 'any' for the first trader on the map that will trade now.", DefaultValue = "any")] string trader = "any")
        {
            if (quantity == 0)
                return Failure("quantity is 0. Use a positive number to buy, a negative number to sell.");

            var traderPawn = OpenTradeSession(negotiator, trader, out var failure);
            if (traderPawn == null)
                return Failure(failure);

            try
            {
                return ExecuteTrade(traderPawn, item, quantity);
            }
            finally
            {
                TradeSession.Close();
            }
        }

        private static object ExecuteTrade(Pawn traderPawn, string item, int quantity)
        {
            var deal = TradeSession.deal;
            var buying = quantity > 0;
            var side = buying ? Transactor.Trader : Transactor.Colony;
            var matches = deal.AllTradeables
                .Where(tradeable => !tradeable.IsCurrency && tradeable.TraderWillTrade && ItemMatches(tradeable, item))
                .ToList();
            var tradeableToUse = matches.FirstOrDefault(tradeable => tradeable.CountHeldBy(side) >= Math.Abs(quantity))
                ?? matches.FirstOrDefault(tradeable => tradeable.CountHeldBy(side) > 0);
            if (tradeableToUse == null)
            {
                return buying
                    ? Failure($"{traderPawn.LabelShort} does not stock '{item}'.")
                    : Failure($"The colony has no '{item}' that {traderPawn.LabelShort} will buy (items must be in the home area or a stockpile).");
            }

            var silverBefore = deal.CurrencyTradeable?.CountHeldBy(Transactor.Colony) ?? 0;
            var adjustment = tradeableToUse.CanAdjustTo(quantity);
            if (!adjustment.Accepted)
                return Failure($"Cannot trade {Math.Abs(quantity)} {tradeableToUse.Label}: {adjustment.Reason} (trader has {tradeableToUse.CountHeldBy(Transactor.Trader)}, colony has {tradeableToUse.CountHeldBy(Transactor.Colony)}).");
            tradeableToUse.AdjustTo(quantity);
            deal.UpdateCurrencyCount();

            var currency = deal.CurrencyTradeable;
            if (currency == null)
                return Failure("This trade has no currency row, so it cannot be paid.");
            var cost = Math.Abs(currency.CountToTransfer);
            if (currency.CountPostDealFor(Transactor.Colony) < 0)
                return Failure($"Not enough silver: {Math.Abs(quantity)} {tradeableToUse.Label} cost {cost}, the colony has {silverBefore} where the trader can see it.");
            if (!deal.DoesTraderHaveEnoughSilver())
                return Failure($"{traderPawn.LabelShort} has only {currency.CountHeldBy(Transactor.Trader)} silver and cannot pay {cost}.");

            var itemLabel = tradeableToUse.Label;
            if (!deal.TryExecute(out var actuallyTraded) || !actuallyTraded)
                return Failure($"The game refused the trade of {Math.Abs(quantity)} {itemLabel}.");

            var silverAfter = TradeSession.deal.CurrencyTradeable?.CountHeldBy(Transactor.Colony) ?? 0;
            var verb = buying ? "Bought" : "Sold";
            return new
            {
                success = true,
                message = $"{verb} {Math.Abs(quantity)} {itemLabel} for {cost} silver with {traderPawn.LabelShort}.",
                silverBefore,
                silverAfter,
                item = itemLabel,
                quantity
            };
        }

        private static Pawn OpenTradeSession(string negotiatorName, string traderName, out string failure)
        {
            failure = null;
            if (Current.Game == null)
            {
                failure = "No game is loaded.";
                return null;
            }
            if (TradeSession.Active)
            {
                failure = "A trade window is already open. Close it first.";
                return null;
            }

            var negotiator = FindColonist(negotiatorName);
            if (negotiator == null)
            {
                failure = UnknownPawnMessage(negotiatorName);
                return null;
            }
            failure = ReasonCannotNegotiate(negotiator);
            if (failure != null)
                return null;

            var traderPawn = FindTrader(negotiator.Map, traderName, out failure);
            if (traderPawn == null)
                return null;
            failure = ReasonCannotTradeWith(negotiator, traderPawn);
            if (failure != null)
                return null;

            TradeSession.SetupWith(traderPawn, negotiator, giftMode: false);
            return traderPawn;
        }

        private static string ReasonCannotNegotiate(Pawn negotiator)
        {
            var name = negotiator.LabelShort;
            if (!negotiator.Spawned)
                return $"{name} is not on a map.";
            if (negotiator.Downed)
                return $"{name} is downed and cannot negotiate.";
            if (negotiator.InMentalState)
                return $"{name} is in a mental break and cannot negotiate.";
            if (!negotiator.health.capacities.CapableOf(PawnCapacityDefOf.Talking))
                return $"{name} cannot talk.";
            if (negotiator.skills == null || negotiator.skills.GetSkill(SkillDefOf.Social).TotallyDisabled)
                return $"{name} is incapable of social work and cannot trade.";
            return null;
        }

        private static string ReasonCannotTradeWith(Pawn negotiator, Pawn traderPawn)
        {
            if (!negotiator.CanReach(traderPawn, PathEndMode.OnCell, Danger.Deadly))
                return $"{negotiator.LabelShort} has no path to {traderPawn.LabelShort}.";
            if (traderPawn.mindState.traderDismissed)
                return $"{traderPawn.LabelShort} was dismissed and no longer trades.";
            var allowed = negotiator.CanTradeWith(traderPawn.Faction, traderPawn.TraderKind);
            if (!allowed.Accepted)
                return $"{negotiator.LabelShort} cannot trade with {traderPawn.LabelShort}: {(allowed.Reason.NullOrEmpty() ? "missing royal title" : allowed.Reason)}.";
            return null;
        }

        private static Pawn FindTrader(Map map, string traderName, out string failure)
        {
            failure = null;
            var traders = map.mapPawns.AllPawnsSpawned.Where(pawn => pawn.CanTradeNow).ToList();
            var wantsAny = string.IsNullOrWhiteSpace(traderName) || SameText(traderName, "any");
            var found = wantsAny ? traders.FirstOrDefault() : traders.FirstOrDefault(pawn => NameMatches(pawn, traderName));
            if (found != null)
                return found;

            if (traders.Count == 0)
                failure = "No trader on the map will trade now.";
            else
                failure = $"No trader named '{traderName}'. Traders on the map: {string.Join(", ", traders.Select(pawn => $"{pawn.LabelShort} ({pawn.TraderKind.label})"))}.";
            return null;
        }

        private static bool ItemMatches(Tradeable tradeable, string item)
        {
            return SameText(tradeable.ThingDef?.defName, item)
                || SameText(tradeable.ThingDef?.label, item)
                || SameText(tradeable.Label, item);
        }

        private static Pawn FindColonist(string name)
        {
            return PawnsFinder.AllMaps_FreeColonists.FirstOrDefault(pawn => NameMatches(pawn, name));
        }

        private static bool NameMatches(Pawn pawn, string name)
        {
            return SameText(pawn.LabelShort, name)
                || SameText(pawn.Name?.ToStringShort, name)
                || SameText(pawn.Name?.ToStringFull, name);
        }

        private static object UnknownPawn(string name)
        {
            return Failure(UnknownPawnMessage(name));
        }

        private static string UnknownPawnMessage(string name)
        {
            var colonistNames = PawnsFinder.AllMaps_FreeColonists.Select(pawn => pawn.LabelShort);
            return $"No free colonist named '{name}'. Colonists: {string.Join(", ", colonistNames)}.";
        }

        private static object Failure(string message)
        {
            return new { success = false, message };
        }

        private static bool SameText(string left, string right)
        {
            return string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }
}
