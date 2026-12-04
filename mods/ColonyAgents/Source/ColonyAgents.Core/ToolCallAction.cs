using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace ColonyAgents.Core
{
    public static class ToolCallAction
    {
        public static bool TryMake(ToolCall call, [NotNullWhen(true)] out ColonistAction? action, out string error, bool personalActionsOnly = false, IReadOnlyList<string>? offeredNames = null)
        {
            action = null;
            error = "";
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(call.ArgumentsJson.Trim().Length == 0 ? "{}" : call.ArgumentsJson);
            }
            catch (JsonException)
            {
                error = call.Name + " arguments are not JSON";
                return false;
            }
            using (document)
            {
                try
                {
                    return MakeFrom(call, document.RootElement, personalActionsOnly, offeredNames, out action, out error);
                }
                catch (InvalidOperationException)
                {
                    action = null;
                    error = call.Name + " arguments hold text that is not valid";
                    return false;
                }
            }
        }

        public static Riders ReadRiders(ToolCall call)
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(call.ArgumentsJson.Trim().Length == 0 ? "{}" : call.ArgumentsJson);
            }
            catch (JsonException)
            {
                return new Riders("", "", "");
            }
            using (document)
            {
                JsonElement arguments = document.RootElement;
                return new Riders(
                    RecentThoughts.Cut(RiderText(arguments, "thought")),
                    PlanNote.Cut(RiderText(arguments, "plan")),
                    IdentityText.Cut(RiderText(arguments, "about_me")));
            }
        }

        private static string RiderText(JsonElement arguments, string name)
        {
            try
            {
                return TryText(arguments, name, out string text) ? text : "";
            }
            catch (InvalidOperationException)
            {
                return "";
            }
        }

        private static bool MakeFrom(ToolCall call, JsonElement arguments, bool personalActionsOnly, IReadOnlyList<string>? offeredNames, [NotNullWhen(true)] out ColonistAction? action, out string error)
        {
            action = null;
            error = "";
            if (personalActionsOnly && !ActionTools.IsPersonalAction(call.Name))
                return Fail(call.Name, "is not offered while only personal actions are on", out error);
            if (offeredNames != null && ActionTools.IsKnownTool(call.Name) && !offeredNames.Contains(call.Name))
                return Fail(call.Name, "is not offered now: " + OfferedTools.Need(call.Name), out error);
            switch (call.Name)
            {
                case "goto":
                    if (!TryInt(arguments, "x", out int gx) || !TryInt(arguments, "z", out int gz))
                        return Fail(call.Name, "needs integer x and z", out error);
                    action = new GoTo(gx, gz);
                    return true;
                case "haul":
                    if (!TryText(arguments, "label", out string haulLabel) || !TryInt(arguments, "x", out int hx) || !TryInt(arguments, "z", out int hz))
                        return Fail(call.Name, "needs a label and integer x and z", out error);
                    action = new Haul(haulLabel, hx, hz);
                    return true;
                case "hunt":
                    if (!TryText(arguments, "label", out string huntLabel))
                        return Fail(call.Name, "needs a label", out error);
                    action = new Hunt(huntLabel);
                    return true;
                case "designate":
                    if (!TryText(arguments, "work", out string workWord) || !MarkRules.TryReadWork(workWord, out WorkToMark work) || !TryInt(arguments, "x", out int dx) || !TryInt(arguments, "z", out int dz))
                        return Fail(call.Name, "needs work (chop, harvest, hunt or mine) and integer x and z", out error);
                    TryText(arguments, "label", out string animalLabel);
                    if (work == WorkToMark.Hunt && animalLabel.Length == 0)
                        return Fail(call.Name + " hunt", "needs label, the animal's label exactly as written in the text", out error);
                    action = new Designate(work, dx, dz, work == WorkToMark.Hunt ? animalLabel : "");
                    return true;
                case "build":
                    if (!TryText(arguments, "what", out string whatWord) || !BuildRules.TryReadKind(whatWord, out BuildingKind what) || !TryInt(arguments, "x", out int bx) || !TryInt(arguments, "z", out int bz))
                        return Fail(call.Name, "needs what (" + BuildRules.KnownWords + ") and integer x and z", out error);
                    action = new PlaceBuilding(what, bx, bz);
                    return true;
                case "zone":
                    if (!TryText(arguments, "kind", out string kindWord) || !ZoneRules.TryReadKind(kindWord, out ZoneKind kind)
                        || !TryInt(arguments, "x", out int zx) || !TryInt(arguments, "z", out int zz) || !TryInt(arguments, "x2", out int zx2) || !TryInt(arguments, "z2", out int zz2))
                        return Fail(call.Name, "needs a kind (stockpile or growing) and integer x, z, x2 and z2", out error);
                    action = new PlaceZone(kind, zx, zz, zx2, zz2);
                    return true;
                case "bill":
                    if (!TryText(arguments, "recipe", out string recipe) || !TryText(arguments, "bench", out string bench))
                        return Fail(call.Name, "needs a recipe and a bench", out error);
                    int keep = 0;
                    if (arguments.TryGetProperty("keep", out _) && (!TryInt(arguments, "keep", out keep) || keep < 1))
                        return Fail(call.Name, "needs a recipe, a bench, and keep as a whole number of at least 1", out error);
                    action = new QueueBill(recipe, bench, keep);
                    return true;
                case "work":
                    if (!TryText(arguments, "type", out string workType) || !TryInt(arguments, "priority", out int priority) || !WorkRules.IsPriority(priority))
                        return Fail(call.Name, "needs a type and an integer priority from 0 to " + WorkRules.LowestPriority, out error);
                    action = new SetWorkPriority(workType, priority);
                    return true;
                case "eat": action = new Eat(); return true;
                case "rest": action = new Rest(); return true;
                case "flee": action = new Flee(); return true;
                case "keep_going": action = new KeepGoing(); return true;
                case "draft": action = new Draft(); return true;
                case "undraft": action = new Undraft(); return true;
                case "attack":
                    if (!TryText(arguments, "label", out string attackLabel))
                        return Fail(call.Name, "needs a label", out error);
                    action = new Attack(attackLabel);
                    return true;
                case "take_shelter": action = new TakeShelter(); return true;
                case "look_soil": action = new LookSoil(); return true;
                case "start_farm": action = new StartFarm(); return true;
                case "set_work":
                    if (!TryText(arguments, "colonist", out string colonist) || !TryText(arguments, "type", out string setType) || !TryInt(arguments, "priority", out int setPriority) || !WorkRules.IsPriority(setPriority))
                        return Fail(call.Name, "needs a colonist, a type and an integer priority from 0 to " + WorkRules.LowestPriority, out error);
                    action = new SetColonistWork(colonist, setType, setPriority);
                    return true;
                case "wait": action = new Wait(); return true;
                case "say":
                    if (!TryText(arguments, "to", out string hearer) || !TryText(arguments, "text", out string spoken))
                        return Fail(call.Name, "needs to (a colonist name) and text", out error);
                    action = new Say(hearer, spoken);
                    return true;
                case "equip":
                    if (!TryText(arguments, "label", out string weaponLabel))
                        return Fail(call.Name, "needs a label", out error);
                    action = new Equip(weaponLabel);
                    return true;
                case "wear":
                    if (!TryText(arguments, "label", out string apparelLabel))
                        return Fail(call.Name, "needs a label", out error);
                    action = new Wear(apparelLabel);
                    return true;
                default:
                    error = "unknown tool \"" + call.Name + "\". Known: " + string.Join(", ", ActionTools.Names());
                    return false;
            }
        }

        private static bool Fail(string name, string need, out string error)
        {
            error = name + " " + need;
            return false;
        }

        private static bool TryInt(JsonElement arguments, string name, out int number)
        {
            number = 0;
            if (arguments.ValueKind != JsonValueKind.Object || !arguments.TryGetProperty(name, out JsonElement value))
                return false;
            if (value.ValueKind == JsonValueKind.Number)
                return value.TryGetInt32(out number);
            return value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
        }

        private static bool TryText(JsonElement arguments, string name, out string text)
        {
            text = "";
            if (arguments.ValueKind != JsonValueKind.Object || !arguments.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String)
                return false;
            text = (value.GetString() ?? "").Trim();
            return text.Length > 0;
        }
    }
}
