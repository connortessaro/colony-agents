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
        public const string MapGrid = "map_grid";
        public const string FindPath = "find_path";
        public const string Pawn = "pawn";
        public const string ComparePawns = "compare_pawns";
        public const string FindThings = "find_things";
        public const string Draft = "draft";
        public const string SetPawn = "set_pawn";
        public const string Forbid = "forbid";
        public const string Saves = "saves";
        public const string Save = "save";
        public const string Load = "load";
        public const string AnswerDialog = "answer_dialog";
        public const string Advance = "advance";
        public const string Pause = "pause";
        public const string Order = "order";
        public const string ListBills = "list_bills";
        public const string AddBill = "add_bill";
        public const string TraderStock = "trader_stock";
        public const string Trade = "trade";
        public const string StartResearch = "start_research";
        public const string MainTabs = "main_tabs";
        public const string WorldTile = "world_tile";
        public const string Caravan = "caravan";
        public const string Designate = "designate";
        public const string Alerts = "alerts";
        public const string Letters = "letters";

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
                MapGrid,
                "Map grid",
                "Reads a rectangle of the map as one character per cell, north row first, plus every visible pawn with its kind, job, lord job, lord toil, destination and the cells it still has to walk, every door with its inside and outside cell, and every trap. rows[0] is maxZ; rows[i][j] is cell (minX + j, maxZ - i). The legend names each character. Never changes the game.",
                false,
                new[]
                {
                    Arg.Number("minX", "West edge. Default 0. Clamped to the map.", min: 0),
                    Arg.Number("minZ", "South edge. Default 0. Clamped to the map.", min: 0),
                    Arg.Number("maxX", "East edge. Default the map's east edge. Clamped to the map.", min: 0),
                    Arg.Number("maxZ", "North edge. Default the map's north edge. Clamped to the map.", min: 0),
                }),
            new ToolSpec(
                FindPath,
                "Find path",
                "Asks the game's path finder for the route between two cells and lists the traps on it. Modes: normal (default) treats your closed doors as walls, as an ordinary raider walks, because a hostile cannot open your doors; doors walks through doors and bashes them, as manhunters and berserk pawns do; walls breaks through anything destroyable, as sappers and breachers do. Never changes the game.",
                false,
                new[]
                {
                    Arg.Number("fromX", "Start cell x.", required: true),
                    Arg.Number("fromZ", "Start cell z.", required: true),
                    Arg.Number("toX", "End cell x.", required: true),
                    Arg.Number("toZ", "End cell z.", required: true),
                    Arg.Choice("mode", "normal (default), doors, or walls.", Routes.PathModes),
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
                Draft,
                "Draft",
                "Drafts or undrafts colonists. Refuses downed pawns. Replies with what changed.",
                true,
                new[]
                {
                    Arg.TextList("pawnIds", "The pawn ids."),
                    Arg.Bool("drafted", "True to draft, false to undraft."),
                }),
            new ToolSpec(
                SetPawn,
                "Set pawn",
                "Sets a colonist's work priorities, self-tend, hostility response, or allowed area, and reads the values back from the game.",
                true,
                new[]
                {
                    Arg.Text("id", "The pawn id, as snapshot reports it.", required: true),
                    Arg.Object("work", "Work type defName to priority, e.g. {\"Cooking\": 1}."),
                    Arg.Bool("selfTend", "Let the pawn tend their own wounds."),
                    Arg.Text("hostilityResponse", "attack, flee, or ignore."),
                    Arg.Text("allowedArea", "An allowed-area label, or unrestricted."),
                }),
            new ToolSpec(
                Forbid,
                "Forbid",
                "Forbids or allows things for colonists by id.",
                true,
                new[]
                {
                    Arg.TextList("ids", "The thing ids."),
                    Arg.Bool("forbidden", "True to forbid."),
                }),
            new ToolSpec(
                Saves,
                "Saves",
                "Lists the saves on disk, newest first, with sizes. Never changes the game.",
                false,
                new[]
                {
                    Arg.Number("limit", "Cap the list. Default 20.", min: 1, max: 200),
                }),
            new ToolSpec(
                Save,
                "Save",
                "Saves the game and verifies the file on disk: exists, larger than 10 KB, written after the call. Refuses to overwrite without overwrite: true.",
                true,
                new[]
                {
                    Arg.Text("name", "The save name.", required: true),
                    Arg.Bool("overwrite", "Replace an existing save of the same name."),
                }),
            new ToolSpec(
                Load,
                "Load",
                "Loads a save. A running advance stops with game_unloaded.",
                true,
                new[]
                {
                    Arg.Text("name", "The save name.", required: true),
                }),
            new ToolSpec(
                AnswerDialog,
                "Answer dialog",
                "Closes a force-pausing window by its windowId. The snapshot names the windows. If the game was paused before the call, it is still paused after it: when closing the window would let time run, the game is paused again in the same call and pausedAgain is true.",
                true,
                new[]
                {
                    Arg.Number("windowId", "The windowId from the snapshot dialogs list.", required: true),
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
                "Pauses the game and stops a running advance. Under a force-pausing dialog it also sets the speed to paused, so closing the dialog later does not let time run. Replies with changed false when the speed was already paused.",
                true,
                new Arg[0]),
            new ToolSpec(
                Order,
                "Order",
                "Gives one colonist a direct order, the same job the right-click menu makes. move walks to a cell; attack shoots with a gun or hits in melee a pawn or the thing on a cell; rescue carries a downed pawn to a bed; tend treats a pawn with the medicine the game picks; tame walks to a wild animal and tames it; equip picks up the weapon on a cell; haul carries the item on a cell to a stockpile. move and attack draft the colonist; the others keep the drafted state. The reply is a success only when the colonist's current job is the ordered one; before and after are read from the game: targetId is the thing the job acts on, and targetCell is where it ends (the stockpile cell for haul, the bed for rescue, the target's cell for attack, tend and equip). move also lists the traps on the planned route, and does not refuse them. When the colonist already does the same job on the same target, nothing is sent.",
                true,
                new[]
                {
                    Arg.Text("pawn", "The colonist: id as snapshot reports it, or name.", required: true),
                    Arg.Choice("action", "What to do.", OrderActions.Names, required: true),
                    Arg.Number("x", "Target cell x. move, equip and haul need a cell."),
                    Arg.Number("z", "Target cell z."),
                    Arg.Text("target", "Target pawn id or name, for attack, rescue and tend, instead of a cell."),
                }),
            new ToolSpec(
                ListBills,
                "List bills",
                "Reads the bills of the workbench on a cell and the recipes it offers now. Any cell of a multi-cell bench works, and a butcher spot counts. Needs no selection and no open tab. Never changes the game.",
                false,
                new[]
                {
                    Arg.Number("x", "Any cell the workbench covers, x.", required: true),
                    Arg.Number("z", "Any cell the workbench covers, z.", required: true),
                }),
            new ToolSpec(
                AddBill,
                "Add bill",
                "Adds a bill to the workbench on a cell, as the Bills tab's Add bill button does, and replies with the bill list before and after, read from the game. Needs no selection and no open tab.",
                true,
                new[]
                {
                    Arg.Number("x", "Any cell the workbench covers, x.", required: true),
                    Arg.Number("z", "Any cell the workbench covers, z.", required: true),
                    Arg.Text("recipe", "Recipe defName or label, any case, such as CookMealSimple or \"cook simple meal\".", required: true),
                    Arg.Choice("repeatMode", "forever (default), count (make count items), or untilYouHave (keep count items in stock).", BillRepeatModes.Names),
                    Arg.Number("count", "How many, for count and untilYouHave.", min: 1),
                }),
            new ToolSpec(
                TraderStock,
                "Trader stock",
                "Lists what a trader on the map sells and buys, priced for this negotiator, without opening the trade window and without walking to the trader. colonyCount and colonySilver count only what the trader can see: items in the home area or a stockpile. Never changes the game.",
                false,
                new[]
                {
                    Arg.Text("negotiator", "The colonist who negotiates: id or name. Their social skill sets the prices.", required: true),
                    Arg.Text("trader", "The trader pawn: id or name. Default any, the first trader on the map that will trade now."),
                }),
            new ToolSpec(
                Trade,
                "Trade",
                "Buys or sells one kind of item with a trader on the map, as the trade window's Accept button does, without opening the window and without running time. A positive quantity buys, a negative one sells. Checks silver on both sides first. Bought goods drop near the trader or its pack animal. The reply has the colony's silver and item count before and after, read from the game.",
                true,
                new[]
                {
                    Arg.Text("negotiator", "The colonist who negotiates: id or name.", required: true),
                    Arg.Text("item", "Item defName or label, any case, such as MedicineHerbal or \"herbal medicine\".", required: true),
                    Arg.Number("quantity", "How many. Positive buys, negative sells.", required: true),
                    Arg.Text("trader", "The trader pawn: id or name. Default any, the first trader on the map that will trade now."),
                }),
            new ToolSpec(
                StartResearch,
                "Start research",
                "Makes a research project the current project, as the Start button in the Research tab does, and replies with the current project before and after, read from the game.",
                true,
                new[]
                {
                    Arg.Text("project", "Research project defName or label, any case, such as Electricity.", required: true),
                }),
            new ToolSpec(
                MainTabs,
                "Main tabs",
                "Reads the bottom button bar (Architect, Work, Manager, Schedule, Assign, Animals, Wildlife, Research, Quests, World, Menu, plus mod-added buttons) or clicks one button, exactly as a real click does: a closed tab opens, an open tab closes, World switches to the world view, Menu opens the main menu. With no arguments it lists every button with its state and never changes the game. Clicking World lands in the world view, where map calls fail until you click another tab. A click that opens a window may force-pause the game.",
                true,
                new[]
                {
                    Arg.Text("click", "The button to click: defName or label, any case, such as Quests or Architect."),
                }),
            new ToolSpec(
                WorldTile,
                "World tile",
                "Reads the generated planet or picks the landing tile on the starting-site page. With no arguments it summarizes the planet by biome when no biome is named, or ranks tiles of one biome best-first when biome is set, with temperature range, rainfall, animal density, hilliness and coast per tile. select picks a tile by id as a click on the world map does; next presses the landing page's Next button once a livable tile is selected. Works on the new-colony pages before any save is loaded.",
                true,
                new[]
                {
                    Arg.Text("biome", "Only tiles of this biome, any case, such as temperate forest."),
                    Arg.Number("limit", "Tiles to return when biome is set. Default 15.", min: 1, max: 200),
                    Arg.Number("neighborsOf", "List the tiles touching this tile id, scored best-first."),
                    Arg.Number("nearTile", "With biome: rank that biome's tiles by distance from this tile id."),
                    Arg.Number("select", "Select this tile id on the landing-site page.", min: 0),
                    Arg.Bool("next", "Press the landing page's Next button."),
                }),
            new ToolSpec(
                Caravan,
                "Caravan",
                "Forms the player caravan from every standing colonist on the loaded map, walks it to another world tile, or reads it. With no arguments it reports tile, destination, pawns and food days. moveTo forms the caravan first when none exists and starts the walk to the tile id; arrival enters the destination tile, so hunting there works with the normal calls. The map view closes when the caravan forms; form before dark or with food packed.",
                true,
                new[]
                {
                    Arg.Bool("form", "Leave the map and form a caravan holding every standing colonist, without moving yet."),
                    Arg.Number("moveTo", "Walk the caravan to this tile id, forming it first when needed.", min: 0),
                    Arg.Bool("enter", "Set up camp on the tile the arrived caravan is holding, generating its map."),
                }),
            new ToolSpec(
                Designate,
                "Designate",
                "Lists every architect designator label per category, or applies one to a rectangle of cells: hunt animals, chop wood, harvest, place blueprints such as the crafting spot or campfire, or cancel cut, hunt, harvest and chop designations with cancel. Labels match any case, such as hunt, chop wood or crafting spot. Cell after cell the designator's own CanDesignateCell gate decides, so refused cells come back in rejectedCells with the game's reason. Hunt also takes target (an animal id from find_things kind pawn) instead of x/z and marks that animal directly.",
                true,
                new[]
                {
                    Arg.Text("designator", "The designator label, any case. Call with no x/z to list them all."),
                    Arg.Text("target", "An animal thing id for the hunt designator, from find_things kind pawn. Takes the place of x/z."),
                    Arg.Number("x", "Target cell x."),
                    Arg.Number("z", "Target cell z."),
                    Arg.Number("width", "Rectangle width. Default 1.", min: 1, max: 250),
                    Arg.Number("height", "Rectangle height. Default 1.", min: 1, max: 250),
                    Arg.Bool("cancel", "Remove cut, hunt, harvest and chop designations on the cells instead."),
                }),
            new ToolSpec(
                Alerts,
                "Alerts",
                "Lists the game's active alerts with label, priority and the first line of the explanation. Never changes the game.",
                false,
                new Arg[0]),
            new ToolSpec(
                Letters,
                "Letters",
                "Lists the letter stack with index, label and whether each letter is dismissible, or dismiss removes one dismissible letter by label or index.",
                true,
                new[]
                {
                    Arg.Text("dismiss", "The letter label or index to remove."),
                }),
        };

        public static ToolSpec? Named(string name) => All.FirstOrDefault(tool => tool.Name == name);
    }
}
