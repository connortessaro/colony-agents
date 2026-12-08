using System.Collections.Generic;
using System.Linq;

namespace ColonyAgents.Core
{
    public enum TurretState { Ready, NoPower, BrokenDown, NoAmmo, NoFuel, NeedsAColonistToManIt }

    public sealed record DefenseReading(string Label, int X, int Z)
    {
        public TurretState? Turret { get; init; }
    }

    public static class DefensesText
    {
        public const int MostTurretsShown = 8;
        public const int MostKindsShown = 6;

        public static string Line(IReadOnlyList<DefenseReading> defenses)
        {
            if (defenses.Count == 0)
                return "Defenses: none built";
            var parts = new List<string>();
            List<DefenseReading> turrets = defenses.Where(defense => defense.Turret != null).ToList();
            parts.AddRange(turrets.Take(MostTurretsShown).Select(turret => turret.Label + " at (" + turret.X + "," + turret.Z + ") " + StateText(turret.Turret!.Value)));
            if (turrets.Count > MostTurretsShown)
                parts.Add((turrets.Count - MostTurretsShown) + " more turrets");
            List<IGrouping<string, DefenseReading>> kinds = defenses.Where(defense => defense.Turret == null).GroupBy(defense => defense.Label).ToList();
            parts.AddRange(kinds.Take(MostKindsShown).Select(KindText));
            if (kinds.Count > MostKindsShown)
                parts.Add((kinds.Count - MostKindsShown) + " more kinds");
            return "Defenses: " + string.Join("; ", parts);
        }

        private static string KindText(IGrouping<string, DefenseReading> kind)
        {
            if (kind.Count() == 1)
                return kind.Key + " at (" + kind.First().X + "," + kind.First().Z + ")";
            return kind.Key + " " + kind.Count() + " between (" + kind.Min(each => each.X) + "," + kind.Min(each => each.Z) + ") and (" + kind.Max(each => each.X) + "," + kind.Max(each => each.Z) + ")";
        }

        private static string StateText(TurretState state)
        {
            return state switch
            {
                TurretState.Ready => "ready",
                TurretState.NoPower => "no power",
                TurretState.BrokenDown => "broken down",
                TurretState.NoAmmo => "no ammo",
                TurretState.NoFuel => "needs rearming",
                _ => "needs a colonist to man it",
            };
        }
    }
}
