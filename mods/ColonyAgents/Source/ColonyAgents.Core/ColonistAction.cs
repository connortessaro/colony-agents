namespace ColonyAgents.Core
{
    public abstract record ColonistAction;

    public sealed record GoTo(int CellX, int CellZ) : ColonistAction;

    public sealed record Haul(string Label, int CellX, int CellZ) : ColonistAction;

    public sealed record Eat : ColonistAction;

    public sealed record Rest : ColonistAction;

    public sealed record Flee : ColonistAction;

    public sealed record Hunt(string Label) : ColonistAction;

    public enum WorkToMark { Chop, Harvest, Hunt, Mine }

    public sealed record Designate(WorkToMark Work, int CellX, int CellZ) : ColonistAction;

    public enum BuildingKind { Campfire, CraftingSpot, SleepingSpot, ButcherSpot, Wall, Door }

    public sealed record PlaceBuilding(BuildingKind What, int CellX, int CellZ) : ColonistAction;

    public enum ZoneKind { Stockpile, Growing }

    public sealed record PlaceZone(ZoneKind Kind, int FromX, int FromZ, int ToX, int ToZ) : ColonistAction;

    public sealed record QueueBill(string Recipe, string Bench) : ColonistAction;

    public sealed record SetWorkPriority(string WorkType, int Priority) : ColonistAction;

    public sealed record KeepGoing : ColonistAction;

    public sealed record Draft : ColonistAction;

    public sealed record Undraft : ColonistAction;

    public sealed record Attack(string Label) : ColonistAction;

    public sealed record TakeShelter : ColonistAction;

    public sealed record Say(string To, string Text) : ColonistAction;

    public sealed record Equip(string Label) : ColonistAction;

    public sealed record Wear(string Label) : ColonistAction;

    public sealed record LookSoil : ColonistAction;

    public sealed record StartFarm : ColonistAction;

    public sealed record SetColonistWork(string Colonist, string WorkType, int Priority) : ColonistAction;

    public sealed record Wait : ColonistAction;


    public abstract record ActionResult;

    public sealed record Done(string Description) : ActionResult;

    public sealed record Refused(string Reason) : ActionResult;
}
