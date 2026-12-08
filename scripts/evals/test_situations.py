from checks import CHECKS
from prompt_facts import read_prompt_facts
from situations import SITUATIONS, splice

RECORDED_PROMPT = """Hostiles on the map: none

Colonists:
  Anna, 27. Traits: Kind. Now: Cooking simple meal. Food 57%, mood 72%, health 100%.
    Skills: Medical 10 (major passion); cannot do: Shooting, Melee
    Work: 1 Doctor
    Weapon: no weapon. Cannot fight: incapable of violence.
  Shad, 29. Traits: Psychopath. Now: sleeping. Food 24%, mood 57%, health 92%.
    Skills: Melee 9 (major passion)
    Work: 2 Hunting
    Weapon: Ruger Redhawk (normal) (.44 Magnum), ranged, has ammo. Can shoot and fight in melee.
  Stanley, 15. Now: hauling. Food 68%, mood 54%, health 100%.
    Skills: Artistic 9 (major passion)
    Work: 1 Doctor
    Weapon: Lee-Enfield (normal) (.303 British), ranged, has ammo. Can shoot and fight in melee.

Weapons lying on the home map:
  wood at (126,99), melee
  slate club (55%) at (118,99), melee

Food: about 3 days left for 3 colonists

Shelter: roofed rooms: 12 cells, (109,107) to (112,109).

Fertile soil with room for a farm:
  (122,115) to (133,126), 144 cells, 0 cells from the colony center

What you know about the colony and the map:
Time: 4th of Jugust, 5500, hour 13, summer, 7 days since landing
Stock on the map:
  Steel x1170
  Medicine x35
  Herbal medicine x4
Buildings:
  Wall x31 at (112,114) (111,114) (112,112)
  Sleeping spot x3 at (111,112) (110,112) (109,112)
  Campfire at (111,108)
Zones:
  Growing zone 1: 91 cells, at (114,103)
  Stockpile zone 1: 71 cells, 24 free, at (126,97)
Bills:
  Cook simple meal at Campfire: have 5 of 30
Alerts:
  Need recreation variety

My last orders, oldest first:
  wait x3: Done: no new orders

Give your orders now by calling tools. Call several tools at once to give several orders."""

CHECK_EACH_SITUATION_TRIGGERS = {
    "raid": "defends_against_hostiles",
    "event": "answers_event",
    "hurt": "beds_the_hurt",
    "unarmed": "arms_a_fighter",
    "storage_full": "makes_a_stockpile",
}


def applying_checks(prompt):
    facts = read_prompt_facts(prompt)
    return {check.name for check in CHECKS if check.applies(facts)}


def test_the_recorded_prompt_is_calm():
    assert applying_checks(RECORDED_PROMPT) == {"valid_order", "every_order_valid", "no_defend_without_hostiles"}


def test_each_situation_adds_exactly_the_fact_its_check_reads():
    calm = applying_checks(RECORDED_PROMPT)
    for situation in SITUATIONS:
        for variant in range(3):
            spliced = splice(RECORDED_PROMPT, situation, variant)
            added = applying_checks(spliced) - calm
            assert CHECK_EACH_SITUATION_TRIGGERS[situation] in added, (situation, variant)
            assert added <= {CHECK_EACH_SITUATION_TRIGGERS[situation]}, (situation, variant, added)


def test_spliced_prompts_open_with_the_urgent_section_and_keep_the_recorded_text():
    for situation in SITUATIONS:
        spliced = splice(RECORDED_PROMPT, situation, 0)
        assert spliced.startswith("Urgent now:")
        assert "Cook simple meal at Campfire: have 5 of 30" in spliced
        assert spliced.endswith("Call several tools at once to give several orders.")


def test_a_raid_names_its_hostiles_in_the_urgent_section():
    spliced = splice(RECORDED_PROMPT, "raid", 0)
    facts = read_prompt_facts(spliced)
    assert f"  {facts.hostile_count} hostile(s) on the home map" in spliced


def test_a_hurt_colonist_lies_among_beds_none_of_them_medical():
    facts = read_prompt_facts(splice(RECORDED_PROMPT, "hurt", 0))
    assert facts.hurt_colonists != ()
    assert facts.has_medical_bed is False


def test_a_downed_colonist_is_no_longer_shown_at_full_health_or_at_work():
    spliced = splice(RECORDED_PROMPT, "hurt", 1)
    shad_line = next(line for line in spliced.splitlines() if line.startswith("  Shad, 29."))
    assert "health 100%" not in shad_line
    assert "sleeping" not in shad_line
    assert "  Shad is downed" in spliced


def test_the_unarmed_fighter_lost_a_weapon_that_now_lies_on_the_map():
    facts = read_prompt_facts(splice(RECORDED_PROMPT, "unarmed", 0))
    assert facts.unarmed_fighters == ("Shad",)
    assert "Ruger Redhawk (normal) (.44 Magnum)" in facts.loose_weapons


def test_variants_differ():
    for situation in SITUATIONS:
        assert splice(RECORDED_PROMPT, situation, 0) != splice(RECORDED_PROMPT, situation, 1)


def test_a_prompt_without_the_current_sections_cannot_be_spliced():
    old = RECORDED_PROMPT.replace("Hostiles on the map: none\n\n", "")
    assert splice(old, "event", 0) is None


def test_unarmed_cannot_be_spliced_when_nobody_holds_a_weapon():
    nobody_armed = RECORDED_PROMPT.replace(
        "Weapon: Ruger Redhawk (normal) (.44 Magnum), ranged, has ammo.", "Weapon: no weapon."
    ).replace("Weapon: Lee-Enfield (normal) (.303 British), ranged, has ammo.", "Weapon: no weapon.")
    assert splice(nobody_armed, "unarmed", 0) is None
