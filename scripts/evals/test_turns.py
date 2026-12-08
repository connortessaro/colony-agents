import json

from situations import SITUATIONS
from test_situations import RECORDED_PROMPT
from turns import RecordedTurn, pick_turns, read_turns

CURRENT = "Hostiles on the map: none\n\nColonists:\n\nWeapons lying on the home map:\n  none seen\n\nZones:\n  Growing zone 1: 9 cells, at (1,1)\n"
OLD = "Colonists:\n\nZones:\n  Growing zone 1: 9 cells, at (1,1)\n"
RAID = "Hostiles on the map: 1, nearest first\n  Warg at (1,1), 3 cells from the colony center\n\nWeapons lying on the home map:\n  none seen\n\nZones:\n  Growing zone 1: 9 cells, at (1,1)\n"
NO_FARM = "Colonists:\n\nZones:\n  none\n"


def turn(run, tick, prompt):
    return RecordedTurn(run=run, tick=tick, prompt=prompt, model="glm-5.3-flash", action="wait")


def write_minds(folder, lines):
    folder.mkdir(parents=True)
    with open(folder / "minds.jsonl", "w") as file:
        for line in lines:
            file.write(json.dumps(line) + "\n")


def test_read_turns_keeps_only_overseer_lines(tmp_path):
    write_minds(tmp_path / "run-a", [
        {"colonist": "Overseer", "tick": 300, "prompt": "p1", "model": "m", "action": "wait"},
        {"colonist": "Anna", "tick": 300, "prompt": "p2", "model": "m", "action": "eat"},
    ])
    assert read_turns(tmp_path) == [RecordedTurn(run="run-a", tick=300, prompt="p1", model="m", action="wait")]


def test_read_turns_skips_lines_that_are_not_json(tmp_path):
    folder = tmp_path / "run-a"
    write_minds(folder, [{"colonist": "Overseer", "tick": 1, "prompt": "p1", "model": "m", "action": "wait"}])
    with open(folder / "minds.jsonl", "a") as file:
        file.write("{cut off\n")
    assert len(read_turns(tmp_path)) == 1


def test_pick_turns_drops_repeated_prompts():
    turns = [turn("a", 1, CURRENT), turn("a", 2, CURRENT), turn("a", 3, CURRENT + "x")]
    assert [each.tick for each in pick_turns(turns, size=10)] == [1, 3]


def test_pick_turns_keeps_every_rare_situation_even_past_the_size():
    turns = [turn("a", 1, RAID), turn("b", 1, NO_FARM), *[turn("c", tick, CURRENT + str(tick)) for tick in range(10)]]
    picked = pick_turns(turns, size=1)
    assert {(each.run, each.tick) for each in picked} == {("a", 1), ("b", 1)}


def test_pick_turns_keeps_every_turn_where_the_game_saw_a_refused_order_repeated():
    refused = OLD + "\nMy last orders, oldest first:\n  designate harvest 131 84: Refused: already marked\n"
    repeated = RecordedTurn(run="a", tick=5, prompt=refused, model="m", action="designate harvest 131 84; wait")
    changed = RecordedTurn(run="a", tick=6, prompt=refused + " ", model="m", action="designate harvest 1 2")
    picked = pick_turns([repeated, changed, *[turn("c", tick, CURRENT + str(tick)) for tick in range(5)]], size=1)
    assert [(each.run, each.tick) for each in picked] == [("a", 5)]


def test_pick_turns_fills_with_current_format_prompts_before_old_ones():
    turns = [turn("old", tick, OLD + str(tick)) for tick in range(5)]
    turns += [turn("new", tick, CURRENT + str(tick)) for tick in range(5)]
    picked = pick_turns(turns, size=3)
    assert [each.run for each in picked] == ["new", "new", "new"]


def test_spliced_turns_take_each_calm_recorded_turn_once_and_name_their_situation():
    calm = [turn("new", tick, RECORDED_PROMPT.replace("wait x3", f"wait x{tick + 3}")) for tick in range(12)]
    picked = pick_turns(calm, size=12, spliced_per_situation=2)
    spliced = [each for each in picked if each.situation]
    assert sorted({each.situation for each in spliced}) == sorted(SITUATIONS)
    assert len(spliced) == 2 * len(SITUATIONS)
    assert len({each.tick for each in spliced}) == len(spliced)
    assert len(picked) == 12
    assert len({each.id for each in picked}) == 12
    assert all(each.id.endswith(each.situation) for each in spliced)


def test_spliced_turns_never_start_from_a_turn_with_a_situation_already():
    raid = RECORDED_PROMPT.replace(
        "Hostiles on the map: none\n",
        "Hostiles on the map: 1, nearest first\n  Warg at (1,1), 3 cells from the colony center\n",
    )
    picked = pick_turns([turn("a", 1, raid)], size=5, spliced_per_situation=1)
    assert [each.situation for each in picked] == [""]


def test_pick_turns_spreads_the_fill_across_the_run():
    turns = [turn("new", tick, CURRENT + str(tick)) for tick in range(9)]
    picked = pick_turns(turns, size=3)
    assert [each.tick for each in picked] == [0, 3, 6]
