from prompt_facts import read_prompt_facts

RAID_PROMPT = """Hostiles on the map: 2, nearest first
  Penitent with club at (242,47), 147 cells from the colony center
  Warrior with ikwa at (249,42), 155 cells from the colony center

Colonists:
  Anna, 27. Traits: Kind. Now: wandering. Food 79%, mood 51%, health 100%.
    Skills: Medical 10 (major passion); cannot do: Shooting, Melee
    Work: 1 Doctor
    Weapon: no weapon. Cannot fight: incapable of violence.
  Shad, 29. Traits: Psychopath. Now: wandering. Food 79%, mood 51%, health 100%.
    Skills: Melee 9 (major passion)
    Work: 2 Hunting
    Weapon: no weapon. Can fight in melee only: incapable of shooting.
  Stanley, 15. Now: hauling. Food 70%, mood 50%, health 100%.
    Skills: Shooting 3
    Work: 2 Hunting
    Weapon: Lee-Enfield (normal) (.303 British), ranged, has ammo. Can shoot and fight in melee.

Weapons lying on the home map:
  slate club (58%) at (118,99), melee
  Ruger Redhawk (normal) (.44 Magnum) at (121,109), ranged, 60 rounds of ammo for it on the map
  and 3 more

Food: about 9 days left for 3 colonists

What you know about the colony and the map:
Zones:
  Stockpile zone 1: 18 cells, 0 free, at (124,111)
Problems:
  no growing zone yet
  12 stacks lie outside storage and the stockpiles have 0 free cells; a bigger stockpile zone gives them room
Alerts:
  none

My last orders, oldest first:
  designate harvest 131 84 x3: Refused: the wild healroot at (131,84) is already marked to harvest
  zone stockpile 116 94 127 99: Done: made a stockpile zone of 72 cells
  arm Shad Ruger Redhawk (normal) (.44 Magnum): Refused: Shad already holds the Ruger Redhawk

Give your orders now by calling tools."""

QUIET_PROMPT = """Hostiles on the map: none

Colonists:
  Shad, 29. Now: wandering. Food 79%, mood 51%, health 100%.
    Skills: Melee 9
    Work: 2 Hunting
    Weapon: Ruger Redhawk (normal) (.44 Magnum), ranged, has ammo. Can shoot and fight in melee.

Weapons lying on the home map:
  none seen

Food: about 9 days left for 1 colonist

What you know about the colony and the map:
Zones:
  Growing zone 1: 144 cells, at (130,118)
  Stockpile zone 1: 18 cells, 12 free, at (124,111)
Alerts:
  none

I have not given any orders yet.

Give your orders now by calling tools."""

OLD_FORMAT_PROMPT = """Colonists:
  Anna, 27. Now: wandering. Food 79%, mood 51%, health 100%.
    Skills: Medical 10
    Work: 1 Doctor

Food: about 9 days left for 3 colonists

What you know about the colony and the map:
Zones:
  none
Recipes at benches:
  none

My last orders, oldest first:
  designate harvest 124 116: Done: marked the wild healroot"""


def test_counts_hostiles_on_the_map():
    assert read_prompt_facts(RAID_PROMPT).hostile_count == 2
    assert read_prompt_facts(QUIET_PROMPT).hostile_count == 0


def test_a_prompt_without_a_hostile_section_has_no_hostiles():
    assert read_prompt_facts(OLD_FORMAT_PROMPT).hostile_count == 0


def test_growing_zone_is_missing_when_the_problems_say_so():
    assert read_prompt_facts(RAID_PROMPT).has_growing_zone is False


def test_growing_zone_is_missing_when_no_zone_is_listed():
    assert read_prompt_facts(OLD_FORMAT_PROMPT).has_growing_zone is False


def test_growing_zone_is_present_when_one_is_listed():
    assert read_prompt_facts(QUIET_PROMPT).has_growing_zone is True


def test_storage_is_full_when_stacks_lie_outside_storage():
    assert read_prompt_facts(RAID_PROMPT).storage_full is True
    assert read_prompt_facts(QUIET_PROMPT).storage_full is False


def test_unarmed_fighters_leave_out_armed_colonists_and_those_who_cannot_fight():
    assert read_prompt_facts(RAID_PROMPT).unarmed_fighters == ("Shad",)
    assert read_prompt_facts(QUIET_PROMPT).unarmed_fighters == ()


def test_loose_weapons_are_the_listed_labels():
    assert read_prompt_facts(RAID_PROMPT).loose_weapons == (
        "slate club (58%)",
        "Ruger Redhawk (normal) (.44 Magnum)",
    )
    assert read_prompt_facts(QUIET_PROMPT).loose_weapons == ()


def test_refused_orders_are_the_refused_action_lines_without_the_repeat_count():
    assert read_prompt_facts(RAID_PROMPT).refused_orders == (
        "designate harvest 131 84",
        "arm Shad Ruger Redhawk (normal) (.44 Magnum)",
    )
    assert read_prompt_facts(OLD_FORMAT_PROMPT).refused_orders == ()


CURRENT_SHAPE_PROMPT = """Urgent now:
  Stanley is downed

Hostiles on the map: none

Events waiting for my answer:
  #4 Wanderer joins (expires in 18 hours): A wanderer named Mara asks to join the colony. Options: Accept, Reject
  #7 Ransom demand: Pirates want silver. Options: Pay 400 silver (not allowed now: not enough silver), Refuse
Recent letters, newest last: Raid (2 hours ago)

Colonists:
  Anna, 27. Now: tending Stanley. Food 79%, mood 51%, health 100%.
    Skills: Medical 10 (major passion)
    Work: 1 Doctor
    Weapon: no weapon. Cannot fight: incapable of violence.
  Stanley, 15. Now: lying down. Food 70%, mood 30%, health 41%.
    Skills: Shooting 3
    Work: 2 Hunting
    Weapon: Lee-Enfield (normal) (.303 British), ranged, has ammo. Can shoot and fight in melee.
    Health: downed, not in a bed; bleeds to death in about 6 hours unless tended; Gunshot on left leg (bleeding 120% of blood a day, needs tending)
  Shad, 29. Now: sleeping. Food 24%, mood 57%, health 92%.
    Skills: Melee 9
    Work: 2 Hunting
    Weapon: Ruger Redhawk (normal) (.44 Magnum), ranged, has ammo. Can shoot and fight in melee.
    Health: in a bed that is not medical; Flu (severity 40% of lethal, immunity 55%, ahead, tended)

Weapons lying on the home map:
  none seen

Food: about 9 days left for 3 colonists

Medicine: Herbal medicine 4
Beds: (111,112), (110,112) medical, (109,112)

Give your orders now by calling tools."""


def test_open_events_are_the_numbers_after_the_hash():
    assert read_prompt_facts(CURRENT_SHAPE_PROMPT).open_events == (4, 7)


def test_no_events_when_the_section_says_none_or_is_missing():
    no_events = CURRENT_SHAPE_PROMPT.replace(
        "  #4 Wanderer joins (expires in 18 hours): A wanderer named Mara asks to join the colony. Options: Accept, Reject\n"
        "  #7 Ransom demand: Pirates want silver. Options: Pay 400 silver (not allowed now: not enough silver), Refuse\n",
        "  none\n",
    )
    assert read_prompt_facts(no_events).open_events == ()
    assert read_prompt_facts(QUIET_PROMPT).open_events == ()


def test_hurt_colonists_are_those_bleeding_or_needing_tending():
    assert read_prompt_facts(CURRENT_SHAPE_PROMPT).hurt_colonists == ("Stanley",)


def test_an_untended_injury_without_bleeding_still_counts_as_hurt():
    cut = CURRENT_SHAPE_PROMPT.replace(
        "Health: downed, not in a bed; bleeds to death in about 6 hours unless tended; Gunshot on left leg (bleeding 120% of blood a day, needs tending)",
        "Health: Cut on left hand (needs tending)",
    )
    assert read_prompt_facts(cut).hurt_colonists == ("Stanley",)


def test_a_medical_bed_is_seen_on_the_beds_line():
    assert read_prompt_facts(CURRENT_SHAPE_PROMPT).has_medical_bed is True
    plain = CURRENT_SHAPE_PROMPT.replace("(110,112) medical", "(110,112)")
    assert read_prompt_facts(plain).has_medical_bed is False
    no_beds = CURRENT_SHAPE_PROMPT.replace("Beds: (111,112), (110,112) medical, (109,112)", "Beds: none")
    assert read_prompt_facts(no_beds).has_medical_bed is False


def test_medical_beds_are_unknown_without_a_beds_line():
    assert read_prompt_facts(RAID_PROMPT).has_medical_bed is None
