# RimMolt Guard

RimMolt Guard is a RimWorld mod. It makes RimMolt's `wait_for_event` tool stop and pause the game for dangers that RimMolt misses.

## The problem it fixes

Two raiders are on the map. You run `uv run rw wait 2`. A muffalo goes manhunter. The hostile count goes from 2 to 3, and the wait keeps running.

RimMolt stops a wait for a threat only when the hostile count goes from 0 to more than 0. The check is in `RimMolt.Bridge/WaitController.cs`, in `Tick`. A manhunter animal sends no letter, so the letter check misses it too.

## What it adds

When the mod is on, a wait also stops for each cause in this table. The `cause` field of the reply names the cause.

| `cause` | The wait stops when |
| --- | --- |
| `colonistDowned` | A colonist who was standing at the start of the wait is downed. |
| `colonistMentalBreak` | A colonist who was calm at the start is in a mental state. Social fights count. |
| `hostileCountIncreased` | The hostile count is higher than at the start. Manhunter animals and berserk pawns count. |
| `colonistInjured` | A colonist's health is lower than at the start. |
| `fireNearColonists` | A fire is within 10 cells of a colonist who had no fire that close at the start. |

Each rule compares the game now with the game at the start of the wait. A colonist who was already downed at the start does not stop the wait again. A colonist who joined during the wait is not compared.

RimMolt's own causes, such as `letter` and `threatAppeared`, still come first. When the count goes from 0 to 1, the reply still says `threatAppeared`.

The reply keeps every field RimMolt sends and adds a few. Here is a shortened example:

```json
{"ok": true, "event": true, "cause": "hostileCountIncreased", "hostileCount": 3, "ticksWaited": 412, "stoppedBy": "RimMoltGuard", "pausedAfter": true, "_paused": true}
```

A colonist cause also adds `colonist` and `colonistId`. The `pause` argument of `wait_for_event` works as before. So does RimMolt's **Allow pausing when a wait ends** setting.

## How it works

The mod uses Harmony. Harmony is a library that runs your own code before or after a game method. The Harmony mod is already in your mod list, and RimMolt needs it too.

The mod adds code after two RimMolt methods:

1. After `WaitController.Begin` starts a wait, the mod records the hostile count, each colonist, and every fire.
2. After each `WaitController.Tick`, while the wait is still open, the mod reads the game again. If a cause applies, it calls RimMolt's own `WaitController.Complete`. That is the method RimMolt calls to end a wait.

`Complete` pauses the game and builds the rest of the reply, so `wait_for_event` replies keep their shape.

The rules are in `Source/WaitStopRules.cs`. That file uses no RimWorld types, so the tests in `Tests/` run without the game.

### Why not a new tool

RimMolt lets another mod add a tool with `ToolRegistry.Register`. A new tool would have to copy RimMolt's wait code, and `rw` would have to call the new tool. The patch is smaller. `rw` and every other client get the fix with no change.

## Build it

You need the .NET SDK, version 9 or later, and the game, RimMolt and Harmony installed through Steam.

Run this command:

```
./build.sh
```

`build.sh` runs the tests, builds `RimMoltGuard.dll`, and puts the mod in `dist/RimMoltGuard`.

The build looks for the game files under your home folder in the usual Steam paths on a Mac. If your files are somewhere else, set these environment variables before you build:

| Variable | Folder that holds |
| --- | --- |
| `SteamApps` | `common/RimWorld` and `workshop/content/294100` |
| `RimWorldManaged` | `Assembly-CSharp.dll` |
| `RimMoltAssemblies` | `RimMolt.dll` |
| `HarmonyAssemblies` | `0Harmony.dll` |

To run only the tests, run `dotnet test Tests`.

## Install it

Ask Connor first. Installing the mod means a game restart, and a restart ends the game that the agent is playing.

1. Save the game.
2. Close RimWorld.
3. Copy the `dist/RimMoltGuard` folder into the game's `Mods` folder. On a Mac, the folder is `~/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorldMac.app/Mods`.
4. Start RimWorld.
5. Open **Mods**, turn on **RimMolt Guard**, and put it below Harmony and RimMolt.
6. Close the **Mods** window. RimWorld restarts to load the mod.

## Turn a cause off

1. Open **Options**, then **Mod settings**, then **RimMolt Guard**.
2. Clear the box next to the cause.

The change takes effect at the next wait. You do not have to restart the game.

You may want to turn off `fireNearColonists` during a big fire. Each colonist who walks up to a fire to put it out stops the wait once.

## Turn the whole mod off

To turn it off for a while, clear all five boxes in the mod settings. No restart is needed.

To remove it, close RimWorld and delete the `RimMoltGuard` folder from the `Mods` folder. Then start RimWorld again.

## If the game fails to load it

1. Close RimWorld.
2. Delete the `RimMoltGuard` folder from the `Mods` folder.
3. Start RimWorld again.

The mod adds nothing to save files, so your saves load without it.

To find out what went wrong, look for lines that start with `[RimMoltGuard]` in the game log, `~/Library/Logs/Ludeon Studios/RimWorld by Ludeon Studios/Player.log`. A RimMolt update can rename the methods the mod uses. In that case, the mod writes one error to the log and does nothing.
