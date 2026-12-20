import argparse
import json
import math
import os
import sys
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import game

PORT = 8777
PICTURE_FOLDER = os.path.expanduser("~/colony-agents/data/viewer")
PICTURE_NAME = "screen"
PICTURE_TIMEOUT_MS = 3000
SPEED_FOR_COMMAND = {"speed1": "Normal", "speed2": "Fast", "speed3": "Superfast"}
ZOOM_STEP_FOR_COMMAND = {"zoom-in": -3, "zoom-out": 3}
ASPECT_RATIO_TOLERANCE = 0.01
KEY_NAME_FOR_BROWSER_KEY = {" ": "Space", "Escape": "Escape", "Enter": "Return", "Tab": "Tab"}

bridge_lock = threading.Lock()
last_good_screen_size = None


def cell_under_pixel(pixel_x, pixel_y, picture_width, picture_height, camera):
    pixels_per_cell = picture_height / (camera["rootSize"] * 2)
    cell_x = camera["mapPosition"]["x"] + (pixel_x - picture_width / 2) / pixels_per_cell
    cell_z = camera["mapPosition"]["z"] - (pixel_y - picture_height / 2) / pixels_per_cell
    return math.floor(cell_x), math.floor(cell_z)


def screen_size_matching_picture(surface_size, picture_width, picture_height):
    width, height = surface_size
    if not width or not height:
        return None
    if abs(width / height - picture_width / picture_height) > ASPECT_RATIO_TOLERANCE:
        return None
    return width, height


def rect_contains(rect, x, y):
    return rect["x"] <= x <= rect["x"] + rect["width"] and rect["y"] <= y <= rect["y"] + rect["height"]


def window_surface_at(surfaces, x, y, screen_size):
    for surface in surfaces:
        rect = surface.get("screenRect")
        if not rect or not surface.get("surfaceTargetId"):
            continue
        if rect["width"] >= screen_size[0] and rect["height"] >= screen_size[1]:
            continue
        if rect_contains(rect, x, y):
            return surface
    return None


def key_name_for_browser_key(browser_key):
    if browser_key in KEY_NAME_FOR_BROWSER_KEY:
        return KEY_NAME_FOR_BROWSER_KEY[browser_key]
    if len(browser_key) == 1 and browser_key.isalnum():
        return browser_key.upper() if browser_key.isalpha() else "Alpha" + browser_key
    return None


def take_picture():
    os.makedirs(PICTURE_FOLDER, exist_ok=True)
    reply = game.call_game_tool_json(
        "rimworld_rimworld_take_screenshot",
        {
            "fileName": PICTURE_NAME,
            "outputDirectory": PICTURE_FOLDER,
            "includeTargets": False,
            "timeoutMs": PICTURE_TIMEOUT_MS,
        },
    )
    with open(reply["path"], "rb") as picture_file:
        return picture_file.read()


def click_on_map(pixel_x, pixel_y, picture_width, picture_height, button):
    camera = game.call_game_tool_json("rimworld_rimworld_get_camera_state", {})
    cell_x, cell_z = cell_under_pixel(pixel_x, pixel_y, picture_width, picture_height, camera)
    reply = game.call_game_tool_json(
        "rimworld_rimworld_click_cell", {"x": cell_x, "z": cell_z, "button": button}
    )
    return f"{button} click on cell {cell_x},{cell_z}: success {reply.get('success')}"


def click_in_window(surface, x, y, button):
    reply = game.call_game_tool_json(
        "rimworld_rimworld_click_ui_point",
        {"targetId": surface["surfaceTargetId"], "x": x, "y": y, "button": button},
    )
    return f"{button} click in {surface.get('label')}: success {reply.get('success')}"


def click_on_button(element, button):
    reply = game.call_game_tool_json(
        "rimworld_rimworld_click_ui_target", {"targetId": element["targetId"], "button": button}
    )
    return f"{button} click on '{element['label']}': success {reply.get('success')}"


def click_at(pixel_x, pixel_y, picture_width, picture_height, button):
    global last_good_screen_size
    surfaces = game.fetch_ui_surfaces()
    measured = screen_size_matching_picture(
        game.screen_size_from_surfaces(surfaces), picture_width, picture_height
    )
    if measured:
        last_good_screen_size = measured
    if not last_good_screen_size:
        return click_on_map(pixel_x, pixel_y, picture_width, picture_height, button)
    scale = last_good_screen_size[0] / picture_width
    x, y = pixel_x * scale, pixel_y * scale
    found = game.pick_ui_element_at(game.collect_ui_elements(surfaces), x, y)
    if found:
        return click_on_button(found[1], button)
    surface = window_surface_at(surfaces, x, y, last_good_screen_size)
    if surface:
        return click_in_window(surface, x, y, button)
    return click_on_map(pixel_x, pixel_y, picture_width, picture_height, button)


def list_main_tab_labels():
    tabs = game.call_game_tool_json("rimworld_rimworld_list_main_tabs", {}).get("tabs", [])
    return [tab["label"] for tab in tabs if tab.get("visible") and not tab.get("disabled")]


def run_command(name):
    if name == "pause":
        game.call_game_tool_json("rimworld_rimworld_set_time_speed", {"speed": "Paused"})
        return "paused"
    if name in SPEED_FOR_COMMAND:
        speed = SPEED_FOR_COMMAND[name]
        game.call_game_tool_json("rimworld_rimworld_set_time_speed", {"speed": speed})
        return f"speed {speed}"
    if name in ZOOM_STEP_FOR_COMMAND:
        game.call_game_tool_json(
            "rimworld_rimworld_zoom_camera", {"delta": ZOOM_STEP_FOR_COMMAND[name]}
        )
        return name
    if name.startswith("tab:"):
        label = name[len("tab:"):]
        game.call_game_tool_json("rimworld_rimworld_open_main_tab", {"mainTabId": label})
        return f"opened {label}"
    return f"unknown command {name}"


def press_key(browser_key, modifiers):
    key_name = key_name_for_browser_key(browser_key)
    if not key_name:
        return f"key {browser_key} is not sent"
    arguments = {"key": key_name}
    if modifiers:
        arguments["modifiers"] = modifiers
    reply = game.call_game_tool_json("rimworld_rimworld_press_key", arguments)
    return f"key {key_name}: success {reply.get('success')}"


PAGE = """<!doctype html>
<html>
<head>
<meta charset="utf-8">
<title>RimWorld viewer</title>
<style>
  body { margin: 0; background: #111; color: #ddd; font: 14px sans-serif; }
  #bar { display: flex; flex-wrap: wrap; gap: 6px; padding: 6px; background: #222; align-items: center; }
  button { background: #333; color: #ddd; border: 1px solid #555; padding: 4px 8px; cursor: pointer; }
  button:disabled { opacity: 0.4; cursor: default; }
  #mode { font-weight: bold; margin-right: 10px; }
  #note { margin-left: auto; color: #9c9; }
  #screen { display: block; width: 100%; height: auto; cursor: crosshair; }
</style>
</head>
<body>
<div id="bar">
  <span id="mode"></span>
  <button data-command="pause">Pause</button>
  <button data-command="speed1">1x</button>
  <button data-command="speed2">2x</button>
  <button data-command="speed3">3x</button>
  <button data-command="zoom-in">Zoom in</button>
  <button data-command="zoom-out">Zoom out</button>
  <span id="tabs"></span>
  <span id="note"></span>
</div>
<img id="screen" alt="game screen" tabindex="0">
<script>
  const screen = document.getElementById("screen");
  const note = document.getElementById("note");
  let controlAllowed = false;

  function showNote(text) { note.textContent = text; }

  async function send(path, body) {
    const reply = await fetch(path, { method: "POST", body: JSON.stringify(body) });
    const answer = await reply.json();
    showNote(answer.message || answer.error || "");
  }

  function refreshPicture() {
    const next = new Image();
    next.onload = () => { screen.src = next.src; setTimeout(refreshPicture, 400); };
    next.onerror = () => { showNote("no picture, retrying"); setTimeout(refreshPicture, 2000); };
    next.src = "/screen.png?time=" + Date.now();
  }

  function pixelPosition(event) {
    const box = screen.getBoundingClientRect();
    return {
      pixelX: (event.clientX - box.left) * screen.naturalWidth / box.width,
      pixelY: (event.clientY - box.top) * screen.naturalHeight / box.height,
      pictureWidth: screen.naturalWidth,
      pictureHeight: screen.naturalHeight,
    };
  }

  screen.addEventListener("click", event => {
    if (controlAllowed) send("/click", { ...pixelPosition(event), button: "left" });
  });
  screen.addEventListener("contextmenu", event => {
    event.preventDefault();
    if (controlAllowed) send("/click", { ...pixelPosition(event), button: "right" });
  });
  screen.addEventListener("wheel", event => {
    event.preventDefault();
    if (controlAllowed) send("/command", { name: event.deltaY < 0 ? "zoom-in" : "zoom-out" });
  }, { passive: false });
  document.addEventListener("keydown", event => {
    if (!controlAllowed || event.metaKey || event.ctrlKey) return;
    event.preventDefault();
    send("/key", { key: event.key, modifiers: event.shiftKey ? "shift" : "" });
  });

  document.querySelectorAll("button[data-command]").forEach(button => {
    button.addEventListener("click", () => send("/command", { name: button.dataset.command }));
  });

  async function start() {
    const info = await (await fetch("/info")).json();
    controlAllowed = info.control;
    document.getElementById("mode").textContent = controlAllowed ? "CONTROL ON" : "VIEW ONLY";
    document.querySelectorAll("button").forEach(button => { button.disabled = !controlAllowed; });
    const tabs = document.getElementById("tabs");
    for (const label of info.tabs) {
      const button = document.createElement("button");
      button.textContent = label;
      button.disabled = !controlAllowed;
      button.addEventListener("click", () => send("/command", { name: "tab:" + label }));
      tabs.appendChild(button);
    }
    refreshPicture();
  }
  start();
</script>
</body>
</html>
"""


def make_handler(control_allowed):
    class ViewerHandler(BaseHTTPRequestHandler):
        def log_message(self, format, *arguments):
            return

        def send_bytes(self, status, content_type, body):
            self.send_response(status)
            self.send_header("Content-Type", content_type)
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Cache-Control", "no-store")
            self.end_headers()
            self.wfile.write(body)

        def send_json(self, status, payload):
            self.send_bytes(status, "application/json", json.dumps(payload).encode())

        def do_GET(self):
            path = self.path.split("?")[0]
            if path == "/":
                self.send_bytes(200, "text/html; charset=utf-8", PAGE.encode())
            elif path == "/screen.png":
                self.answer_with_bridge(lambda: ("image", take_picture()))
            elif path == "/info":
                self.answer_with_bridge(lambda: ("json", {"control": control_allowed, "tabs": list_main_tab_labels()}))
            else:
                self.send_json(404, {"error": "not found"})

        def do_POST(self):
            if not control_allowed:
                self.send_json(403, {"error": "view only: start the viewer with --control"})
                return
            length = int(self.headers.get("Content-Length", 0))
            body = json.loads(self.rfile.read(length) or b"{}")
            path = self.path.split("?")[0]
            if path == "/click":
                self.answer_with_bridge(lambda: ("json", {"message": click_at(
                    body["pixelX"], body["pixelY"], body["pictureWidth"], body["pictureHeight"], body["button"]
                )}))
            elif path == "/command":
                self.answer_with_bridge(lambda: ("json", {"message": run_command(body["name"])}))
            elif path == "/key":
                self.answer_with_bridge(lambda: ("json", {"message": press_key(body["key"], body.get("modifiers", ""))}))
            else:
                self.send_json(404, {"error": "not found"})

        def answer_with_bridge(self, work):
            try:
                with bridge_lock:
                    kind, payload = work()
            except Exception as error:
                self.send_json(503, {"error": f"game did not answer: {error}"})
                return
            if kind == "image":
                self.send_bytes(200, "image/png", payload)
            else:
                self.send_json(200, payload)

    return ViewerHandler


def main():
    parser = argparse.ArgumentParser(description="Watch the game in a browser. Clicks only with --control.")
    parser.add_argument("--control", action="store_true", help="allow clicks, keys and speed buttons")
    parser.add_argument("--port", type=int, default=PORT)
    arguments = parser.parse_args()
    server = ThreadingHTTPServer(("127.0.0.1", arguments.port), make_handler(arguments.control))
    mode = "control on" if arguments.control else "view only"
    print(f"viewer ({mode}) at http://127.0.0.1:{arguments.port}/")
    server.serve_forever()


if __name__ == "__main__":
    main()
