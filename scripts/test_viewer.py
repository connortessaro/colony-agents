import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import viewer

CAMERA = {"rootSize": 24, "mapPosition": {"x": 125, "z": 115}}
PICTURE_WIDTH = 1920
PICTURE_HEIGHT = 1080


def test_the_middle_of_the_picture_is_the_cell_under_the_camera():
    assert viewer.cell_under_pixel(960, 540, PICTURE_WIDTH, PICTURE_HEIGHT, CAMERA) == (125, 115)


def test_a_pixel_right_of_the_middle_is_a_higher_cell_x():
    assert viewer.cell_under_pixel(1005, 540, PICTURE_WIDTH, PICTURE_HEIGHT, CAMERA) == (127, 115)


def test_a_pixel_below_the_middle_is_a_lower_cell_z():
    assert viewer.cell_under_pixel(960, 650, PICTURE_WIDTH, PICTURE_HEIGHT, CAMERA) == (125, 110)


def test_pixels_measured_on_the_colonists_give_their_cells():
    assert viewer.cell_under_pixel(1005, 650, PICTURE_WIDTH, PICTURE_HEIGHT, CAMERA) == (127, 110)
    assert viewer.cell_under_pixel(780, 735, PICTURE_WIDTH, PICTURE_HEIGHT, CAMERA) == (117, 106)
    assert viewer.cell_under_pixel(837, 585, PICTURE_WIDTH, PICTURE_HEIGHT, CAMERA) == (119, 113)


def test_zooming_out_makes_the_same_pixel_offset_cover_more_cells():
    zoomed_out = {"rootSize": 48, "mapPosition": {"x": 125, "z": 115}}
    assert viewer.cell_under_pixel(1005, 540, PICTURE_WIDTH, PICTURE_HEIGHT, zoomed_out) == (129, 115)


def test_a_surface_size_with_the_picture_shape_is_accepted():
    assert viewer.screen_size_matching_picture((960, 540), PICTURE_WIDTH, PICTURE_HEIGHT) == (960, 540)


def test_a_surface_size_with_another_shape_is_rejected():
    assert viewer.screen_size_matching_picture((480, 270 + 100), PICTURE_WIDTH, PICTURE_HEIGHT) is None


def test_no_surface_size_is_rejected():
    assert viewer.screen_size_matching_picture((0, 0), PICTURE_WIDTH, PICTURE_HEIGHT) is None


def test_a_window_surface_is_found_but_the_full_screen_surface_is_skipped():
    full_screen = {
        "surfaceTargetId": "surface:gizmos",
        "screenRect": {"x": 0, "y": 0, "width": 960, "height": 540},
    }
    work_tab = {
        "surfaceTargetId": "surface:work",
        "label": "Work",
        "screenRect": {"x": 100, "y": 50, "width": 400, "height": 300},
    }
    found = viewer.window_surface_at([full_screen, work_tab], 200, 100, (960, 540))
    assert found is work_tab


def test_a_point_outside_every_window_finds_no_surface():
    work_tab = {
        "surfaceTargetId": "surface:work",
        "screenRect": {"x": 100, "y": 50, "width": 400, "height": 300},
    }
    assert viewer.window_surface_at([work_tab], 700, 500, (960, 540)) is None


def test_browser_keys_become_game_key_names():
    assert viewer.key_name_for_browser_key(" ") == "Space"
    assert viewer.key_name_for_browser_key("a") == "A"
    assert viewer.key_name_for_browser_key("1") == "Alpha1"
    assert viewer.key_name_for_browser_key("Escape") == "Escape"


def test_keys_the_game_has_no_name_for_are_not_sent():
    assert viewer.key_name_for_browser_key("F13") is None
    assert viewer.key_name_for_browser_key("Dead") is None
