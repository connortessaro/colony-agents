using System.Collections.Generic;

namespace AgentBridge.Core
{
    public sealed class InjurySeen
    {
        public int Id;
        public string Label = "";
        public string Part = "";
        public double Severity;
        public bool Bleeding;
        public bool Tended;
    }

    public sealed class ColonistSeen
    {
        public string Id = "";
        public string Name = "";
        public int X;
        public int Z;
        public bool Downed;
        public string? MentalState;
        public List<InjurySeen> Injuries = new List<InjurySeen>();
        public int? JobId;
        public string? JobText;
        public int TicksUntilBleedOut = int.MaxValue;
    }

    public sealed class HostileSeen
    {
        public string Id = "";
        public string Label = "";
        public string Kind = "";
        public string Why = "";
        public int X;
        public int Z;
        public bool Downed;
        public double MoveSpeedCellsPerSecond;
    }

    public sealed class SpotSeen
    {
        public string Id = "";
        public string Label = "";
        public int X;
        public int Z;
    }

    public sealed class LetterSeen
    {
        public int Id;
        public string Label = "";
    }

    public sealed class FoodSeen
    {
        public double Nutrition;
        public int Eaters;
    }

    public sealed class DialogSeen
    {
        public int WindowId;
        public string Kind = "";
        public string? Title;
        public string? Text;
        public List<string> Choices = new List<string>();
    }

    public sealed class Observation
    {
        public long Tick;
        public List<ColonistSeen> Colonists = new List<ColonistSeen>();
        public List<HostileSeen> Hostiles = new List<HostileSeen>();
        public List<LetterSeen> Letters = new List<LetterSeen>();
        public List<SpotSeen>? Fires;
        public List<SpotSeen>? Beds;
        public FoodSeen? Food;
    }

    public sealed class Sections
    {
        public static readonly Sections All = new Sections { FiresAndBeds = true, Food = true };
        public static readonly Sections EveryTick = new Sections();

        public bool FiresAndBeds;
        public bool Food;
    }

    public sealed class FrameSeen
    {
        public bool GameChanged;
        public DialogSeen? Dialog;
        public bool PausedBySomeoneElse;
    }

    public sealed class ClockSeen
    {
        public bool GameLoaded;
        public long Tick;
        public int Day;
        public string Quadrum = "";
        public int Year;
        public double Hour;
        public string Speed = "paused";
        public bool DialogForcePause;
        public bool LoadingForcePause;
        public bool PausedByAgent;
    }

    public sealed class ThoughtSeen
    {
        public string Label = "";
        public double Mood;
    }

    public sealed class HeldItemSeen
    {
        public string Label = "";
        public string Where = "";
        public int Count;
        public string Def = "";
        public string? LoadedAmmo;
        public int? AmmoCount;
    }

    public sealed class ColonistRecord
    {
        public string Id = "";
        public string Name = "";
        public int X;
        public int Z;
        public bool Drafted;
        public bool Downed;
        public string? MentalState;
        public string? JobKind;
        public string? JobText;
        public string? JobTargetId;
        public double HealthFraction;
        public double PainFraction;
        public double MoveSpeedCellsPerSecond;
        public double BleedRatePerDay;
        public int TicksUntilBleedOut = int.MaxValue;
        public bool SelfTend;
        public bool DoctorWorkDisabled;
        public int? MedicineSkill;
        public double? FoodFraction;
        public double? RestFraction;
        public double? MoodFraction;
        public double? BreakThresholdFraction;
        public List<ThoughtSeen> Thoughts = new List<ThoughtSeen>();
        public List<string> Traits = new List<string>();
        public List<HeldItemSeen> Held = new List<HeldItemSeen>();
        public string? WeaponLabel;
        public double? WeaponRangeCells;
        public double? RangedDamagePerSecond;
        public double? MeleeDamagePerSecond;
        public double? BloodLossFraction;
        public List<InjurySeen> Injuries = new List<InjurySeen>();
        public Dictionary<string, double> Skills = new Dictionary<string, double>();
        public Dictionary<string, int> Work = new Dictionary<string, int>();
    }

    public sealed class SnapshotSeen
    {
        public List<ColonistRecord> Colonists = new List<ColonistRecord>();
        public List<HostileSeen> Hostiles = new List<HostileSeen>();
        public List<DialogSeen> Dialogs = new List<DialogSeen>();
    }

    public sealed class ServerInfoSeen
    {
        public string GameVersion = "";
        public bool GameLoaded;
        public string? Colony;
        public List<string> Mods = new List<string>();
        public int SelfCheckPassed;
        public List<string> SelfCheckFailed = new List<string>();
        public List<string> DisabledTools = new List<string>();
    }
}
