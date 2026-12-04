namespace ColonyAgents.Core
{
    public abstract record ColonistAction
    {
        public abstract string Line { get; }

        public abstract bool StartsJob { get; }
    }

    public sealed record GoTo(int CellX, int CellZ) : ColonistAction
    {
        public override string Line => "goto " + CellX + " " + CellZ;
        public override bool StartsJob => true;
    }

    public sealed record Haul(string Label, int CellX, int CellZ) : ColonistAction
    {
        public override string Line => "haul " + Label + " " + CellX + " " + CellZ;
        public override bool StartsJob => true;
    }

    public sealed record Eat : ColonistAction
    {
        public override string Line => "eat";
        public override bool StartsJob => true;
    }

    public sealed record Rest : ColonistAction
    {
        public override string Line => "rest";
        public override bool StartsJob => true;
    }

    public sealed record Flee : ColonistAction
    {
        public override string Line => "flee";
        public override bool StartsJob => true;
    }

    public sealed record Hunt(string Label) : ColonistAction
    {
        public override string Line => "hunt " + Label;
        public override bool StartsJob => true;
    }

    public enum WorkToMark { Chop, Harvest, Hunt, Mine }

    public sealed record Designate(WorkToMark Work, int CellX, int CellZ, string Label = "") : ColonistAction
    {
        public override string Line => "designate " + MarkRules.Word(Work) + (Label.Length > 0 ? " " + Label : "") + " " + CellX + " " + CellZ;
        public override bool StartsJob => false;
    }

    public enum BuildingKind { Campfire, CraftingSpot, SleepingSpot, ButcherSpot, Wall, Door }

    public sealed record PlaceBuilding(BuildingKind What, int CellX, int CellZ) : ColonistAction
    {
        public override string Line => "build " + BuildRules.Word(What) + " " + CellX + " " + CellZ;
        public override bool StartsJob => false;
    }

    public enum ZoneKind { Stockpile, Growing }

    public sealed record PlaceZone(ZoneKind Kind, int FromX, int FromZ, int ToX, int ToZ) : ColonistAction
    {
        public override string Line => "zone " + ZoneRules.Word(Kind) + " " + FromX + " " + FromZ + " " + ToX + " " + ToZ;
        public override bool StartsJob => false;
    }

    public sealed record QueueBill(string Recipe, string Bench, int Keep = 0) : ColonistAction
    {
        public override string Line => "bill " + Recipe + " at " + Bench + (Keep > 0 ? " keep " + Keep : "");
        public override bool StartsJob => false;
    }

    public sealed record SetWorkPriority(string WorkType, int Priority) : ColonistAction
    {
        public override string Line => "work " + WorkType + " " + Priority;
        public override bool StartsJob => false;
    }

    public sealed record KeepGoing : ColonistAction
    {
        public override string Line => "keep going";
        public override bool StartsJob => false;
    }

    public sealed record Draft : ColonistAction
    {
        public override string Line => "draft";
        public override bool StartsJob => false;
    }

    public sealed record Undraft : ColonistAction
    {
        public override string Line => "undraft";
        public override bool StartsJob => false;
    }

    public sealed record Attack(string Label) : ColonistAction
    {
        public override string Line => "attack " + Label;
        public override bool StartsJob => true;
    }

    public sealed record TakeShelter : ColonistAction
    {
        public override string Line => "take_shelter";
        public override bool StartsJob => true;
    }

    public sealed record Say(string To, string Text) : ColonistAction
    {
        public override string Line => "say " + To + " " + Text;
        public override bool StartsJob => false;
    }

    public sealed record Equip(string Label) : ColonistAction
    {
        public override string Line => "equip " + Label;
        public override bool StartsJob => true;
    }

    public sealed record Wear(string Label) : ColonistAction
    {
        public override string Line => "wear " + Label;
        public override bool StartsJob => true;
    }

    public sealed record LookSoil : ColonistAction
    {
        public override string Line => "look_soil";
        public override bool StartsJob => false;
    }

    public sealed record StartFarm : ColonistAction
    {
        public override string Line => "start_farm";
        public override bool StartsJob => false;
    }

    public sealed record SetColonistWork(string Colonist, string WorkType, int Priority) : ColonistAction
    {
        public override string Line => "set_work " + Colonist + " " + WorkType + " " + Priority;
        public override bool StartsJob => false;
    }

    public sealed record Wait : ColonistAction
    {
        public override string Line => "wait";
        public override bool StartsJob => false;
    }


    public abstract record ActionResult;

    public sealed record Done(string Description) : ActionResult;

    public sealed record Refused(string Reason) : ActionResult;
}
