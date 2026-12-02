using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public sealed class ToolSpec
    {
        public ToolSpec(string name, string title, string description, bool changesGame, IReadOnlyList<Arg> arguments)
        {
            Name = name;
            Title = title;
            Description = description;
            ChangesGame = changesGame;
            Arguments = arguments;
        }

        public string Name { get; }

        public string Title { get; }

        public string Description { get; }

        public bool ChangesGame { get; }

        public IReadOnlyList<Arg> Arguments { get; }

        public Json ToListEntry()
        {
            return Json.Object(
                ("name", Name),
                ("title", Title),
                ("description", Description),
                ("inputSchema", ArgumentChecker.ObjectSchema(Arguments)),
                ("annotations", Json.Object(
                    ("title", Title),
                    ("readOnlyHint", !ChangesGame),
                    ("destructiveHint", false),
                    ("openWorldHint", false))));
        }
    }

        public static class EventsKinds
    {
        public static readonly IReadOnlyList<string> All = new[]
        {
            "new_hostile", "injury", "downed", "mental_break", "mental_break_ended",
            "fire", "force_pause_window", "letter", "advance_started", "advance_stopped", "game_loaded",
        };
    }

    public static class Tools
    {
        public const string ServerInfo = "server_info";
        public const string Snapshot = "snapshot";
        public const string Events = "events";
        public const string MapView = "map_view";
        public const string Pawn = "pawn";
        public const string ComparePawns = "compare_pawns";
        public const string FindThings = "find_things";
        public const string Advance = "advance";
        public const string Pause = "pause";

        public static readonly IReadOnlyList<ToolSpec> All = new List<ToolSpec>
        {
            new ToolSpec(
                ServerInfo,
                "Server info",
                "Shows the mod version, the RimWorld version, the active mods, the self-check result, and any disabled tools. Never changes the game.",
                false,
                new Arg[0]),
            new ToolSpec(
                Snapshot,
                "Snapshot",
                "Returns the colony in one call: colonists with derived facts such as move speed and hours to bleed out, hostiles with the nearest colonist, and open dialogs. Never changes the game, and never pauses it.",
                false,
                new[]
                {
                    Arg.ChoiceList("sections", "The parts to return. Leave it out to get all.", SnapshotReply.SectionNames),
                }),
            new ToolSpec(
                Events,
                "Events",
                "Reads the event log since a sequence number: new hostiles, injuries, downed pawns, mental breaks, fires, force-pausing windows, letters, and advance stops. Nothing is forgotten between calls; the reply says how many events fell out of the ring. Never changes the game.",
                false,
                new[]
                {
                    Arg.Number("since", "Return events after this sequence number. 0 returns the newest events.", required: true, min: 0),
                    Arg.ChoiceList("kinds", "Keep only these kinds. Leave it out to keep all.", EventsKinds.All),
                    Arg.Text("pawnId", "Keep only events naming this pawn."),
                    Arg.Number("limit", "Cap the reply. Default 100.", min: 1, max: 5000),
                }),
            new ToolSpec(
                MapView,
                "Map view",
                "Draws a small text map around a cell: walls, doors with their inside and outside cells, own traps, colonists, hostiles, animals, fires, and beds. Never changes the game.",
                false,
                new[]
                {
                    Arg.Number("x", "Center cell x.", required: true),
                    Arg.Number("z", "Center cell z.", required: true),
                    Arg.Number("radius", "Cells from the center. Default 8, max 30.", min: 2, max: 30),
                }),
            new ToolSpec(
                Pawn,
                "Pawn",
                "Everything about one colonist: injuries, blood loss, hours to bleed out, move speed, skills, work priorities, self-tend. Never changes the game.",
                false,
                new[]
                {
                    Arg.Text("id", "The pawn id, as snapshot reports it.", required: true),
                }),
            new ToolSpec(
                ComparePawns,
                "Compare pawns",
                "Two pawns side by side: speed, health, hours to bleed out, weapon, range, damage per second, and a labelled estimate of who goes down first. Never changes the game.",
                false,
                new[]
                {
                    Arg.Text("a", "First pawn id.", required: true),
                    Arg.Text("b", "Second pawn id.", required: true),
                }),
            new ToolSpec(
                FindThings,
                "Find things",
                "Lists things on the map by kind, with ids, cells, forbidden state, and stack counts. Never changes the game.",
                false,
                new[]
                {
                    Arg.Choice("kind", "What to look for.", new[] { "pawn", "item", "building", "plant", "corpse" }, required: true),
                    Arg.Text("def", "Keep only this defName."),
                    Arg.Number("x", "Search around this cell."),
                    Arg.Number("z", "Search around this cell."),
                    Arg.Number("radius", "Search radius with x and z. Default 40."),
                    Arg.Choice("faction", "Keep only things of this side.", new[] { "player", "hostile", "none" }),
                    Arg.Bool("forbidden", "Keep only forbidden things."),
                    Arg.Number("limit", "Cap the reply. Default 50.", min: 1, max: 5000),
                }),
            new ToolSpec(
                Advance,
                "Advance time",
                "Lets game time run, checks the stop conditions on every tick, and pauses the game when one fires, when the hours run out, or when maxRealSeconds runs out. Leave out stopWhen to get every default stop condition. A dialog that force-pauses the game always stops it. A new advance replaces a running one.",
                true,
                new[]
                {
                    Arg.Number("hours", "Game hours to run, from 0.01 to 24.", required: true, min: 0.01, max: 24),
                    Arg.Choice("speed", "Game speed. Default fast.", new[] { "normal", "fast", "superfast" }),
                    Arg.KindList("stopWhen", "Stop conditions. Leave it out to get the default list.", StopKinds.Variants()),
                    Arg.Number("maxRealSeconds", "Real seconds before the advance stops. Default 90.", min: 5, max: 100),
                }),
            new ToolSpec(
                Pause,
                "Pause",
                "Pauses the game and stops a running advance. Replies with changed false when the game was already paused.",
                true,
                new Arg[0]),
        };

        public static ToolSpec? Named(string name) => All.FirstOrDefault(tool => tool.Name == name);
    }
}
