using System;
using System.Collections.Generic;
using System.Linq;
using AgentBridge.Core;
using RimWorld;
using System.Reflection;
using Verse;

namespace AgentBridge.Game
{
    public static class WorldUiTools
    {
        public static ToolResult Designate(Json arguments)
        {
            Map? map = Find.CurrentMap;
            if (map == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No map is loaded.", "Load a save first."));
            }
            bool cancel = arguments.Get("cancel")?.AsBool ?? false;
            if (!arguments.Has("x") || !arguments.Has("z"))
            {
                return ToolResult.Done(WorldUiRules.DesignatorListReply(ListDesignators()));
            }
            IntVec3 cell = MapTools.CellArgument(arguments, "x", "z");
            string? wanted = arguments.TextOrNull("designator");
            if (wanted == null)
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.NotFound,
                    "The apply call needs a designator label.",
                    "Call with no x/z to list every designator label per category."));
            }
            int width = (int)(arguments.NumberOrNull("width") ?? 1);
            int height = (int)(arguments.NumberOrNull("height") ?? 1);
            Designator? designator = FindDesignator(wanted, map);
            if (designator == null)
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.NotInList,
                    "No designator is named " + wanted + ".",
                    "Call with no x/z to list every designator label per category."));
            }
            int accepted = 0;
            var rejected = new List<string>();
            var acceptedCells = new List<IntVec3>();
            for (int dz = 0; dz < height; dz++)
            {
                for (int dx = 0; dx < width; dx++)
                {
                    IntVec3 target = new IntVec3(cell.x + dx, cell.y, cell.z + dz);
                    if (!target.InBounds(map))
                    {
                        continue;
                    }
                    if (cancel)
                    {
                        bool removed = false;
                        foreach (Designation designation in map.designationManager.AllDesignationsAt(target).ToList())
                        {
                            map.designationManager.RemoveDesignation(designation);
                            removed = true;
                        }
                        if (removed)
                        {
                            accepted++;
                        }
                        else
                        {
                            rejected.Add(target.ToString());
                        }
                        continue;
                    }
                    AcceptanceReport report = designator.CanDesignateCell(target);
                    if (report.Accepted)
                    {
                        acceptedCells.Add(target);
                    }
                    else
                    {
                        rejected.Add(target + ": " + report.Reason);
                    }
                }
            }
            if (acceptedCells.Count > 0)
            {
                designator.DesignateMultiCell(acceptedCells);
            }
            return ToolResult.Done(WorldUiRules.DesignateReply(designator.LabelCap, accepted, acceptedCells.Count, rejected));
        }

        private static IEnumerable<(string Category, string Label, bool Visible)> ListDesignators()
        {
            foreach (DesignationCategoryDef category in DefDatabase<DesignationCategoryDef>.AllDefsListForReading)
            {
                foreach (Designator designator in DesignatorsOf(category))
                {
                    yield return (category.defName, designator.LabelCap, designator.Visible);
                }
            }
        }

        private static System.Collections.Generic.IEnumerable<Designator> DesignatorsOf(DesignationCategoryDef category)
        {
            var field = typeof(DesignationCategoryDef).GetField("resolvedDesignators", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return field?.GetValue(category) as System.Collections.Generic.IEnumerable<Designator> ?? Enumerable.Empty<Designator>();
        }

        private static Designator? FindDesignator(string wanted, Map map)
        {
            foreach (DesignationCategoryDef category in DefDatabase<DesignationCategoryDef>.AllDefsListForReading)
            {
                Designator? match = DesignatorsOf(category)
                    .FirstOrDefault(designator => PawnNames.SameText(designator.LabelCap, wanted));
                if (match != null)
                {
                    AttachMap(match, map);
                    return match;
                }
            }
            return null;
        }

        private static void AttachMap(Designator designator, Map map)
        {
            var property = typeof(Designator).GetProperty("Map", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (property?.GetSetMethod(true) != null)
            {
                property.SetValue(designator, map);
                return;
            }
            var backing = typeof(Designator).GetField("<Map>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? typeof(Designator).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                    .FirstOrDefault(field => field.FieldType.Name == "Map");
            backing?.SetValue(designator, map);
        }

        public static ToolResult Alerts(Json arguments)
        {
            if (Current.Game == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No game is loaded.", "Load a save first."));
            }
            var readout = ((UIRoot_Play)Find.UIRoot).alerts;
            var alertsField = typeof(AlertsReadout).GetField("activeAlerts", BindingFlags.NonPublic | BindingFlags.Instance);
            var alerts = alertsField?.GetValue(readout) as System.Collections.IEnumerable;
            var rows = new List<(string Label, string Priority, string? Explanation)>();
            if (alerts != null)
            {
                foreach (object entry in alerts)
                {
                    Alert alert = (Alert)entry;
                    if (!alert.Active)
                    {
                        continue;
                    }
                    string explanation = alert.GetExplanation().ToString().Split('\n').FirstOrDefault();
                    rows.Add((
                        alert.Label,
                        alert.Priority.ToString(),
                        explanation));
                }
            }
            return ToolResult.Done(WorldUiRules.AlertsReply(rows));
        }

        public static ToolResult Letters(Json arguments)
        {
            if (Current.Game == null)
            {
                return ToolResult.Refused(new Refusal(RefusalCode.NoGame, "No game is loaded.", "Load a save first."));
            }
            LetterStack stack = Find.LetterStack;
            string? dismiss = arguments.TextOrNull("dismiss");
            var letters = stack.LettersListForReading;
            if (dismiss == null)
            {
                var rows = new List<(int, string, string, bool)>();
                for (int index = 0; index < letters.Count; index++)
                {
                    Letter letter = letters[index];
                    rows.Add((index, letter.Label.ToString(), letter.def.defName, letter.CanDismissWithRightClick));
                }
                return ToolResult.Done(WorldUiRules.LettersReply(rows));
            }
            Letter? chosen = letters.FirstOrDefault(letter =>
                PawnNames.SameText(dismiss, letter.def.label)
                || PawnNames.SameText(dismiss, letter.Label.ToString())
                || (int.TryParse(dismiss, out int index) && letters.IndexOf(letter) == index));
            if (chosen == null)
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.NotInList,
                    "No letter is named " + dismiss + ".",
                    "Call with no arguments to list the letters and their indexes."));
            }
            if (!chosen.CanDismissWithRightClick)
            {
                return ToolResult.Refused(new Refusal(
                    RefusalCode.NotNow,
                    "The letter " + chosen.Label + " is not dismissible.",
                    "Letters tied to quests or threats stay until the game closes them."));
            }
            stack.RemoveLetter(chosen);
            return ToolResult.Done(WorldUiRules.DismissReply(chosen.def.label));
        }
    }
}
