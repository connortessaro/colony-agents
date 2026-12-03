using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public static class PawnNames
    {
        public static bool Matches(string wanted, string id, string? labelShort, string? nameShort, string? nameFull)
        {
            return SameText(id, wanted) || SameText(labelShort, wanted) || SameText(nameShort, wanted) || SameText(nameFull, wanted);
        }

        public static bool SameText(string? left, string? right)
        {
            return left != null && right != null && string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }

    public enum OrderTargetKind
    {
        Cell,
        PawnOrCell,
    }

    public sealed class OrderAction
    {
        public OrderAction(string name, bool draftsPawn, bool needsHands, OrderTargetKind target)
        {
            Name = name;
            DraftsPawn = draftsPawn;
            NeedsHands = needsHands;
            Target = target;
        }

        public string Name { get; }

        public bool DraftsPawn { get; }

        public bool NeedsHands { get; }

        public OrderTargetKind Target { get; }
    }

    public static class OrderActions
    {
        public static readonly IReadOnlyList<OrderAction> All = new[]
        {
            new OrderAction("move", draftsPawn: true, needsHands: false, OrderTargetKind.Cell),
            new OrderAction("attack", draftsPawn: true, needsHands: false, OrderTargetKind.PawnOrCell),
            new OrderAction("rescue", draftsPawn: false, needsHands: true, OrderTargetKind.PawnOrCell),
            new OrderAction("tend", draftsPawn: false, needsHands: true, OrderTargetKind.PawnOrCell),
            new OrderAction("tame", draftsPawn: false, needsHands: true, OrderTargetKind.PawnOrCell),
            new OrderAction("equip", draftsPawn: false, needsHands: true, OrderTargetKind.Cell),
            new OrderAction("haul", draftsPawn: false, needsHands: true, OrderTargetKind.Cell),
        };

        public static readonly IReadOnlyList<string> Names = All.Select(action => action.Name).ToList();

        public static OrderAction Named(string name) => All.First(action => action.Name == name);
    }

    public sealed class OrdererSeen
    {
        public string Name = "";
        public bool Spawned;
        public bool Downed;
        public string? MentalState;
        public bool CanMove;
        public bool CanManipulate;
        public bool CanBeDrafted;
    }

    public sealed class JobSeen
    {
        public string Def = "";
        public string? TargetId;
        public Cell? TargetCell;

        public Json ToJson()
        {
            return Json.Object(
                ("job", Def),
                ("targetId", TargetId),
                ("targetCell", TargetCell.HasValue ? TargetCell.Value.ToObject() : Json.Null));
        }
    }

    public sealed class JobTargetSeen
    {
        public string? ThingId;
        public Cell? Cell;
    }

    public enum JobTargetSlot
    {
        A,
        B,
    }

    public static class JobTargets
    {
        private static readonly (JobTargetSlot Thing, JobTargetSlot Cell) FirstTargetOnly = (JobTargetSlot.A, JobTargetSlot.A);

        public static readonly IReadOnlyDictionary<string, (JobTargetSlot Thing, JobTargetSlot Cell)> SlotsByJobDef =
            new Dictionary<string, (JobTargetSlot Thing, JobTargetSlot Cell)>
            {
                ["Goto"] = (JobTargetSlot.A, JobTargetSlot.A),
                ["HaulToCell"] = (JobTargetSlot.A, JobTargetSlot.B),
                ["HaulToContainer"] = (JobTargetSlot.A, JobTargetSlot.B),
                ["Tame"] = (JobTargetSlot.A, JobTargetSlot.A),
                ["Rescue"] = (JobTargetSlot.A, JobTargetSlot.B),
                ["AttackStatic"] = (JobTargetSlot.A, JobTargetSlot.A),
                ["AttackMelee"] = (JobTargetSlot.A, JobTargetSlot.A),
                ["Equip"] = (JobTargetSlot.A, JobTargetSlot.A),
                ["TendPatient"] = (JobTargetSlot.A, JobTargetSlot.A),
            };

        public static JobSeen Read(string jobDef, JobTargetSeen targetA, JobTargetSeen targetB)
        {
            (JobTargetSlot Thing, JobTargetSlot Cell) slots = SlotsByJobDef.TryGetValue(jobDef, out var listed) ? listed : FirstTargetOnly;
            JobTargetSeen thingTarget = slots.Thing == JobTargetSlot.A ? targetA : targetB;
            JobTargetSeen cellTarget = slots.Cell == JobTargetSlot.A ? targetA : targetB;
            return new JobSeen
            {
                Def = jobDef,
                TargetId = thingTarget.ThingId,
                TargetCell = cellTarget.Cell,
            };
        }
    }

    public sealed class OrderDone
    {
        public string PawnId = "";
        public string PawnName = "";
        public string Action = "";
        public string Message = "";
        public bool Changed;
        public JobSeen? JobBefore;
        public JobSeen? JobAfter;
        public bool DraftedBefore;
        public bool DraftedAfter;
        public List<Cell>? PlannedPath;
        public List<TrapOnRoute>? TrapsOnPath;
    }

    public static class OrderRules
    {
        public static Refusal? CheckTarget(OrderAction action, bool hasX, bool hasZ, bool hasTarget)
        {
            if (hasX != hasZ)
            {
                return new Refusal(RefusalCode.MissingArgument, "order needs both `x` and `z`, or neither.", "Send the cell as `x` and `z` together.");
            }
            bool hasCell = hasX;
            if (action.Target == OrderTargetKind.Cell)
            {
                if (hasTarget)
                {
                    return new Refusal(RefusalCode.UnknownArgument, action.Name + " does not take `target`.", action.Name + " needs the cell as `x` and `z`.");
                }
                if (!hasCell)
                {
                    return new Refusal(RefusalCode.MissingArgument, action.Name + " needs `x` and `z`.", "Send the cell of the " + CellMeaning(action.Name) + ".");
                }
                return null;
            }
            if (hasTarget && hasCell)
            {
                return new Refusal(RefusalCode.UnknownArgument, action.Name + " takes `target` or `x` and `z`, not both.", "Send the pawn as `target`, or its cell as `x` and `z`.");
            }
            if (!hasTarget && !hasCell)
            {
                return new Refusal(RefusalCode.MissingArgument, action.Name + " needs `target` or `x` and `z`.", "Send the pawn id or name as `target`, or its cell as `x` and `z`.");
            }
            return null;
        }

        public static Refusal? WhyCannotTakeOrder(OrderAction action, OrdererSeen pawn)
        {
            string? why = null;
            if (!pawn.Spawned)
            {
                why = pawn.Name + " is not on a map (in a caravan, or being carried).";
            }
            else if (pawn.Downed)
            {
                why = pawn.Name + " is downed and cannot act.";
            }
            else if (pawn.MentalState != null)
            {
                why = pawn.Name + " is in a mental break (" + pawn.MentalState + ") and takes no orders.";
            }
            else if (!pawn.CanMove)
            {
                why = pawn.Name + " cannot move.";
            }
            else if (action.NeedsHands && !pawn.CanManipulate)
            {
                why = pawn.Name + " cannot use their hands.";
            }
            else if (action.DraftsPawn && !pawn.CanBeDrafted)
            {
                why = pawn.Name + " cannot be drafted.";
            }
            return why == null ? null : new Refusal(RefusalCode.NotNow, why, "Pick another colonist, or wait until " + pawn.Name + " can act.");
        }

        public static Refusal JobNotTaken(string pawnName, string plannedJob, JobSeen? jobBefore, JobSeen? jobNow, bool draftedNow)
        {
            return RefusedAfterTrying(
                pawnName + " did not start " + plannedJob + ". The current job is " + (jobNow?.Def ?? "none") + ".",
                "The pawn may be busy with a job it cannot drop. Wait a moment, then order again.",
                jobBefore, jobNow, draftedNow);
        }

        public static Refusal GameRefusedAfterDraft(string why, JobSeen? jobBefore, JobSeen? jobNow, bool draftedNow)
        {
            return RefusedAfterTrying(why, "The game said no after the colonist was drafted. The draft was undone.", jobBefore, jobNow, draftedNow);
        }

        public static bool SameJob(JobSeen? a, JobSeen? b)
        {
            if (a == null || b == null)
            {
                return a == null && b == null;
            }
            return a.Def == b.Def
                && a.TargetId == b.TargetId
                && a.TargetCell.HasValue == b.TargetCell.HasValue
                && (!a.TargetCell.HasValue || (a.TargetCell.Value.X == b.TargetCell!.Value.X && a.TargetCell.Value.Z == b.TargetCell.Value.Z));
        }

        private static Refusal RefusedAfterTrying(string message, string hint, JobSeen? jobBefore, JobSeen? jobNow, bool draftedNow)
        {
            bool jobInterrupted = jobBefore != null && !SameJob(jobBefore, jobNow);
            return new Refusal(
                RefusalCode.RefusedByGame,
                message,
                hint,
                Json.Object(("job", jobNow?.Def), ("drafted", draftedNow), ("jobInterrupted", jobInterrupted)),
                nothingChanged: !jobInterrupted);
        }

        public static Json Reply(OrderDone done)
        {
            Json reply = Json.Object(
                ("changed", done.Changed),
                ("pawnId", done.PawnId),
                ("pawn", done.PawnName),
                ("action", done.Action),
                ("message", done.Message),
                ("before", State(done.JobBefore, done.DraftedBefore)),
                ("after", State(done.JobAfter, done.DraftedAfter)));
            if (done.PlannedPath != null)
            {
                reply.Set("plannedPath", Routes.CellsJson(done.PlannedPath));
                reply.Set("trapsOnPath", Routes.TrapsJson(done.TrapsOnPath ?? new List<TrapOnRoute>()));
            }
            return reply;
        }

        private static Json State(JobSeen? job, bool drafted)
        {
            Json state = job == null ? Json.Object(("job", Json.Null)) : job.ToJson();
            return state.Set("drafted", drafted);
        }

        private static string CellMeaning(string action)
        {
            switch (action)
            {
                case "equip": return "weapon";
                case "haul": return "item";
                default: return "destination";
            }
        }
    }
}
