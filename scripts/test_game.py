import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import game


def test_normal_speed_is_always_allowed():
    assert game.fast_run_refusal("Normal", 25000) is None


def test_superfast_is_allowed_for_10_seconds():
    assert game.fast_run_refusal("Superfast", 10000) is None


def test_superfast_refused_when_longer_than_10_seconds():
    message = game.fast_run_refusal("Superfast", 25000)
    assert message is not None
    assert "10000 ms" in message


def test_ultrafast_is_always_refused():
    assert game.fast_run_refusal("Ultrafast", 5000) is not None


def test_load_refused_when_a_colonist_is_alive_and_no_permission():
    message = game.load_refusal(False, ["Snorton"], True)
    assert message is not None
    assert "Snorton is alive" in message


def test_load_allowed_with_permission_file():
    assert game.load_refusal(True, ["Snorton"], True) is None


def test_load_allowed_when_nobody_is_alive():
    assert game.load_refusal(False, [], True) is None


def test_plain_text_no_attention_reply_means_no_item():
    assert game.attention_item_from_text("Game 'rimworld' has no open attention item.") is None


def test_json_reply_with_null_attention_means_no_item():
    assert game.attention_item_from_text('{"attention":null,"blocking":false}') is None


def test_json_reply_with_attention_returns_the_item():
    text = '{"attention":{"attentionId":"attn_1","summary":"bad argument"}}'
    assert game.attention_item_from_text(text) == {"attentionId": "attn_1", "summary": "bad argument"}


def test_plain_text_open_item_reply_gives_the_item_with_the_whole_text_as_summary():
    item = game.attention_item_from_text(OPEN_ATTENTION_ITEM_REPLY)
    assert item == {"attentionId": "attn_2", "summary": OPEN_ATTENTION_ITEM_REPLY}


BLOCKED_CALL_REPLY = (
    "Tool call \"rimworld_rimworld_list_colonists\" for game \"rimworld\" was not executed because important "
    "game information requires acknowledgement. Summary: RimWorld logged a error message: Resolution too "
    "small (960x540), resetting UI scale to 1.. Review it with games_get_attention, acknowledge it with "
    "games_ack_attention, then retry the original call."
)
OPEN_ATTENTION_ITEM_REPLY = (
    "Game 'rimworld' has an open error attention item 'attn_2'. RimWorld logged a error message: "
    "Resolution too small (960x540), resetting UI scale to 1."
)


class FakeGabs:
    def __init__(self, game_tool_replies):
        self.game_tool_replies = list(game_tool_replies)
        self.calls = []

    def post_to_gabs(self, tool_name, arguments):
        self.calls.append((tool_name, arguments))
        if tool_name == "games_call_tool":
            return self.game_tool_replies.pop(0)
        if tool_name == "games_get_attention":
            return OPEN_ATTENTION_ITEM_REPLY
        if tool_name == "games_ack_attention":
            return '{"acknowledged":true}'
        raise AssertionError("the script sent an unexpected GABS tool: " + tool_name)

    def calls_to(self, tool_name):
        return [arguments for called, arguments in self.calls if called == tool_name]


def test_call_game_tool_acknowledges_the_open_item_and_retries_the_call_once(monkeypatch):
    retried_reply = '{"colonists":[],"count":0,"success":true}'
    gabs = FakeGabs([BLOCKED_CALL_REPLY, retried_reply])
    monkeypatch.setattr(game, "post_to_gabs", gabs.post_to_gabs)

    reply = game.call_game_tool("rimworld_rimworld_list_colonists", {})

    assert reply == retried_reply
    assert [tool_name for tool_name, arguments in gabs.calls] == [
        "games_call_tool",
        "games_get_attention",
        "games_ack_attention",
        "games_call_tool",
    ]
    assert gabs.calls_to("games_ack_attention") == [{"gameId": "rimworld", "attentionId": "attn_2"}]


def test_a_reply_that_is_not_json_stops_the_script_naming_the_tool(monkeypatch):
    gabs = FakeGabs([""])
    monkeypatch.setattr(game, "post_to_gabs", gabs.post_to_gabs)

    with pytest.raises(SystemExit) as stopped:
        game.call_game_tool_json("rimworld_rimworld_load_game_ready", {})

    assert "rimworld_rimworld_load_game_ready" in str(stopped.value)


def test_load_refused_after_a_restart_with_no_game_loaded():
    message = game.load_refusal(False, [], False)
    assert message is not None
    assert "restart" in message


def test_load_allowed_with_permission_file_even_with_no_game_loaded():
    assert game.load_refusal(True, [], False) is None


def test_pick_gizmo_matches_label_ignoring_case():
    gizmos = [{"id": "a", "label": "Draft"}, {"id": "b", "label": "Fire at will"}, {"id": "c", "label": None}]
    picked = game.pick_gizmo_by_label(gizmos, "fire AT will")
    assert picked is not None
    assert picked["id"] == "b"


def test_pick_gizmo_returns_none_when_no_label_matches():
    assert game.pick_gizmo_by_label([{"id": "a", "label": "Draft"}], "Fire at will") is None


def test_melee_menu_label_is_refused():
    assert game.melee_label_refusal("Melee attack Canto") is not None
    assert game.melee_label_refusal("Fire at Canto") is None


def test_tool_names_are_filtered_by_query():
    text = "Tool names for game 'rimworld' (3 shown of 3 matching):\nrimworld_rimworld_click_cell\nrimworld_rimworld_press_key\nrimworld_colony_order\nUse games_tool_detail with one of these names."
    assert game.tool_names_from_text(text, "click") == ["rimworld_rimworld_click_cell"]
    assert len(game.tool_names_from_text(text, None)) == 3


BUTTONS = [
    ("Inspect", {"label": "Health", "actionable": True, "disabled": False, "targetId": "a"}),
    ("Inspect", {"label": "Health log", "actionable": True, "disabled": False, "targetId": "b"}),
    ("Inspect", {"label": "Bio", "actionable": True, "disabled": True, "targetId": "c"}),
    ("Inspect", {"label": "O", "actionable": False, "targetId": "d"}),
]


def test_exact_label_wins_over_partial_match():
    matches = game.pick_ui_elements(BUTTONS, "health")
    assert [element["targetId"] for _, element in matches] == ["a"]


def test_partial_label_returns_every_match():
    matches = game.pick_ui_elements(BUTTONS, "heal")
    assert [element["targetId"] for _, element in matches] == ["a", "b"]


def test_disabled_and_non_actionable_elements_are_skipped():
    assert game.pick_ui_elements(BUTTONS, "Bio") == []
    picked_ids = [element["targetId"] for _, element in game.pick_ui_elements(BUTTONS, "o")]
    assert "d" not in picked_ids and "c" not in picked_ids


def test_cell_image_note_tells_where_a_cell_sits_in_the_picture():
    note = game.cell_image_note(55, 90, 12, 10, 84)
    assert "84 pixels" in note
    assert "column 0" in note and "row 756" in note


def test_play_for_longer_than_25_seconds_is_refused():
    message = game.long_run_refusal("rimworld_rimworld_play_for", {"durationMs": 60000})
    assert message is not None
    assert "25000" in message


def test_play_for_25_seconds_is_allowed():
    assert game.long_run_refusal("rimworld_rimworld_play_for", {"durationMs": 25000}) is None


def test_play_until_letter_over_25_seconds_is_refused():
    assert game.long_run_refusal("rimworld_rimworld_play_until_letter", {"timeoutMs": 600000}) is not None


def test_play_until_letter_without_timeout_gets_a_25_second_limit():
    arguments = game.with_safe_run_limit("rimworld_rimworld_play_until_letter", {"speed": "Normal"})
    assert arguments["timeoutMs"] == 25000


def test_other_tools_are_left_alone():
    arguments = {"x": 1}
    assert game.with_safe_run_limit("rimworld_rimworld_get_cell_info", arguments) == {"x": 1}


MAP_ELEMENTS = [
    ("Inspect", {"label": "Health", "actionable": True, "disabled": False, "targetId": "a", "screenRect": {"x": 360, "y": 824, "width": 72, "height": 30}}),
    ("Inspect", {"label": "Needs", "actionable": True, "disabled": False, "targetId": "b", "screenRect": {"x": 432, "y": 824, "width": 72, "height": 30}}),
    ("Big", {"label": "Whole panel", "actionable": True, "disabled": False, "targetId": "c", "screenRect": {"x": 300, "y": 800, "width": 400, "height": 200}}),
    ("Inspect", {"label": "Label only", "actionable": False, "targetId": "d", "screenRect": {"x": 0, "y": 0, "width": 10, "height": 10}}),
]


def test_button_map_keys_are_centre_coordinates_and_values_are_names():
    button_map = game.ui_button_map(MAP_ELEMENTS)
    assert button_map["396,839"] == "Health"
    assert button_map["468,839"] == "Needs"
    assert "Label only" not in button_map.values()


def test_element_at_point_prefers_the_smallest_button_under_it():
    found = game.pick_ui_element_at(MAP_ELEMENTS, 400, 830)
    assert found is not None
    surface, element = found
    assert element["targetId"] == "a"


def test_element_at_point_finds_the_big_one_outside_the_small_buttons():
    found = game.pick_ui_element_at(MAP_ELEMENTS, 650, 950)
    assert found is not None
    surface, element = found
    assert element["targetId"] == "c"


def test_no_element_at_an_empty_point():
    assert game.pick_ui_element_at(MAP_ELEMENTS, 5, 5) is None


def test_point_words_are_read_from_a_comma_or_a_space():
    assert game.parse_point(["396,839"]) == (396, 839)
    assert game.parse_point(["396", "839"]) == (396, 839)
    assert game.parse_point(["Health"]) is None


def test_screen_size_is_the_largest_surface_extent():
    surfaces = [{"screenRect": {"x": 0, "y": 0, "width": 1728, "height": 1054}}, {"screenRect": {"x": 0, "y": 854, "width": 432, "height": 165}}]
    assert game.screen_size_from_surfaces(surfaces) == (1728, 1054)


def make_cell(x, z, terrain="Gravel", things=None, walkable=True, fogged=False, zone=None):
    cell = {"x": x, "z": z, "terrain": terrain, "walkable": walkable, "fogged": fogged, "things": things or []}
    if zone:
        cell["zone"] = zone
    return cell


WOODEN_WALL = {"defName": "Wall", "label": "Wooden wall", "hitPoints": 195}
CAMPFIRE = {"defName": "Campfire", "label": "Campfire", "hitPoints": 80}
GRASS = {"defName": "Plant_Grass", "label": "Grass", "hitPoints": 85}


def test_open_ground_is_a_dot_and_a_wall_is_a_hash():
    assert game.cell_symbol(make_cell(1, 1), None) == "."
    assert game.cell_symbol(make_cell(1, 1, things=[WOODEN_WALL], walkable=False), None) == "#"


def test_a_pawn_wins_over_whatever_it_stands_on():
    cell = make_cell(1, 1, things=[CAMPFIRE])
    assert game.cell_symbol(cell, "colonist") == "@"
    assert game.cell_symbol(cell, "hostile") == "!"
    assert game.cell_symbol(cell, "animal") == "a"


def test_fogged_cell_is_a_question_mark():
    assert game.cell_symbol(make_cell(1, 1, fogged=True), None) == "?"


def test_grass_does_not_hide_the_ground_but_other_things_show_as_o():
    assert game.cell_symbol(make_cell(1, 1, things=[GRASS]), None) == "."
    assert game.cell_symbol(make_cell(1, 1, things=[CAMPFIRE]), None) == "o"


def test_door_and_tree_have_their_own_symbols():
    door = {"defName": "Door", "label": "Wooden door", "hitPoints": 100}
    tree = {"defName": "Plant_TreeOak", "label": "Oak tree", "hitPoints": 200}
    assert game.cell_symbol(make_cell(1, 1, things=[door]), None) == "+"
    assert game.cell_symbol(make_cell(1, 1, things=[tree], walkable=False), None) == "T"


def test_blocked_ground_with_no_thing_is_a_tilde():
    assert game.cell_symbol(make_cell(1, 1, terrain="Water_Deep", walkable=False), None) == "~"


def test_color_markup_is_removed_from_labels():
    assert game.strip_markup("Snorton<color=#999999FF>, Coma child</color>") == "Snorton, Coma child"


def test_ruler_prints_tens_digit_over_ones_digit():
    tens, ones = game.ruler_lines(58, 5)
    assert tens == "55666"
    assert ones == "89012"


def test_map_rectangle_bigger_than_32_is_refused():
    assert game.map_rect_refusal(33, 10) is not None
    assert game.map_rect_refusal(32, 32) is None
    assert game.map_rect_refusal(0, 5) is not None


def test_map_text_has_north_at_the_top_and_z_numbers_on_the_left():
    cells = [make_cell(x, z) for z in (5, 6) for x in (10, 11)]
    cells[3] = make_cell(11, 6, things=[WOODEN_WALL], walkable=False)
    text = game.format_map(10, 5, 2, 2, cells, [])
    lines = text.split("\n")
    top_row = next(line for line in lines if line.startswith("  6 "))
    bottom_row = next(line for line in lines if line.startswith("  5 "))
    assert top_row.endswith(".#")
    assert bottom_row.endswith("..")
    assert lines.index(top_row) < lines.index(bottom_row)


def test_map_text_lists_things_grouped_with_their_cells_and_skips_grass():
    cells = [
        make_cell(10, 5, things=[CAMPFIRE]),
        make_cell(11, 5, things=[GRASS]),
        make_cell(10, 6, things=[WOODEN_WALL], walkable=False),
        make_cell(11, 6, things=[WOODEN_WALL], walkable=False),
    ]
    text = game.format_map(10, 5, 2, 2, cells, [])
    assert "Wooden wall: (10,6) (11,6)" in text
    assert "Campfire: (10,5)" in text
    assert "Grass" not in text


def test_map_text_lists_pawns_inside_the_rectangle_only():
    cells = [make_cell(x, z) for z in (5, 6) for x in (10, 11)]
    pawns = [
        {"kind": "colonist", "name": "Snorton", "x": 10, "z": 5, "job": "sleeping."},
        {"kind": "animal", "name": "emu", "x": 99, "z": 99, "job": "sleeping."},
    ]
    text = game.format_map(10, 5, 2, 2, cells, pawns)
    assert "colonist Snorton (10,5): sleeping." in text
    assert "emu (99,99)" not in text
    assert "1 more pawn outside this rectangle" in text
    assert "@" in text


def test_map_text_stops_listing_cells_after_eight_per_thing():
    cells = [make_cell(x, 5, things=[WOODEN_WALL], walkable=False) for x in range(10, 22)]
    text = game.format_map(10, 5, 12, 1, cells, [])
    assert "and 4 more" in text


def test_screen_size_is_remembered_when_the_logs_folder_is_missing(tmp_path, monkeypatch):
    monkeypatch.setattr(game, "SCREEN_SIZE_FILE", str(tmp_path / "logs" / "screen-size"))
    surfaces = [{"screenRect": {"x": 0, "y": 0, "width": 1728, "height": 1054}}]

    assert game.remembered_screen_size(surfaces) == (1728, 1054)
    assert (tmp_path / "logs" / "screen-size").read_text() == "1728 1054"
