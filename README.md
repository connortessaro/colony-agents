# Colony Agents

[![CI](https://github.com/connortessaro/colony-agents/actions/workflows/ci.yml/badge.svg)](https://github.com/connortessaro/colony-agents/actions/workflows/ci.yml)

A RimWorld mod where every colonist has a mind of their own, run by a language model. A mind sees what its colonist sees, remembers what happened to them, and picks what they do next by calling a tool. RimWorld still runs the simulation: walking, fighting, building, and every job.

This is the goal, not what works today. A raid could look like this:

```text
Day 14, 9 PM. Two raiders come from the east.

Shad      "Raiders at the east wall. I'm getting behind it."
          takes cover at (104,98)
Stanley   downed by the stockpile, bleeding
Anna      "Stanley is down. I'm bringing him inside."
          carries Stanley to his bed
Anna      "He's in bed. Tending him now."
          tends Stanley
```

No colony-wide planner gives these orders. Each line comes from one colonist's mind, and colonists hear each other talk.

## How one mind works

1. Something happens to a colonist, or the routine wait runs out. The mind wakes.
2. The mind writes a prompt from what its colonist can know: body, needs, mood, skills, gear, what is in sight, the other colonists, what they said, and its own memory.
3. The prompt goes to the model on a background thread.
4. The model replies with one tool call, such as `take_shelter`, `eat`, `flee`, or `say`.
5. On the game thread, the mod turns the call into a RimWorld job and puts it at the front of the colonist's think tree.
6. The colonist's next prompt says how the job ended, and why it failed if it did.

More detail: [architecture](docs/ARCHITECTURE.md), [vision and release plan](docs/VISION.md).

## Status

Work in progress. Colonists can eat, rest, flee, take shelter, attack, undraft, talk, pick up weapons and apparel, and keep going with their current job. [docs/VISION.md](docs/VISION.md) has the release plan.

## Build and test

You need:

- The .NET 10 SDK.
- [uv](https://docs.astral.sh/uv/) for the Python tests.

```sh
mods/ColonyAgents/build.sh
```

This builds the mod into `mods/ColonyAgents/1.7/Assemblies/` and runs the C# and Python tests. [CI](.github/workflows/ci.yml) runs the same build and tests on Linux for every pull request and every push to `main`.

The game project compiles against RimWorld's `Assembly-CSharp.dll`, `UnityStubs.dll`, and `Waylith.dll`. The build looks for them in the Steam install folder on macOS. If your game is in another folder, set `Managed` to it, for example `Managed="/path/to/RimWorld.app/Contents/MacOS" mods/ColonyAgents/build.sh`. If that folder has no `Assembly-CSharp.dll`, the build uses the [`Krafs.Rimworld.Ref`](https://www.nuget.org/packages/Krafs.Rimworld.Ref) package instead. The package holds reference assemblies for RimWorld 1.7.5028. A reference assembly keeps a DLL's types and method signatures and drops the code. The compiler needs nothing more, so you can build the mod without the game. The game project also compiles against Harmony through the [`Lib.Harmony.Ref`](https://www.nuget.org/packages/Lib.Harmony.Ref) package, with or without the game.

## Install and run

1. Install [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077). Put the `mods/ColonyAgents` folder, or a symlink to it, in RimWorld's `Mods` folder, and load it after Harmony.
2. Create `~/.colony-agents.conf` with a model that speaks the OpenAI chat completions format and supports tool calls. The mod sends requests to `baseUrl` plus `/chat/completions`:

   ```text
   baseUrl=https://your-provider.example/v1
   apiKey=your-key
   model=your-model-name
   ```

3. In RimWorld, open Options, Mod Settings, Colony Agents, and turn on **Let AI minds play the colonists**. It is off by default.

The mod writes one line per decision to `~/colony-agents/data/minds.jsonl` and the colony state to `~/colony-agents/data/state.json`.

Between routine calls a mind waits 10 seconds, growing to 30 while nothing changes, and it wakes early when something happens to its colonist. When a game reaches the limit on calls per colonist per in-game day, the minds stop in that game. The settings window shows why and can resume them.

## Layout

| Path | What is in it |
| --- | --- |
| `mods/ColonyAgents/Source/ColonyAgents.Core` | Rules and prompt text with no RimWorld dependency, so they can be tested alone |
| `mods/ColonyAgents/Source/ColonyAgents.Game` | The part that talks to RimWorld: minds, wakes, model calls, turning actions into jobs |
| `mods/ColonyAgents/Tests` | C# tests for Core |
| `scripts` | `verify.py` for scripted live checks against a fake model, a runner that drives a live game for several in-game days or through a saved raid or fire, `scenarios.py` to make those saves, and a viewer for the runs |
| `docs` | Vision and architecture |

The runner and viewer in `scripts` are for development. They talk to a running game through a [GABS](https://github.com/pardeike/GABS) server at `http://localhost:8765/mcp`, with the [RimBridgeServer](https://github.com/pardeike/RimBridgeServer) mod loaded. They also call a `colony_pawn_status` tool and load a save named `starting-save-3`, and this repository has neither. You do not need them to build or play the mod.

## Not affiliated

RimWorld is a trademark of Ludeon Studios. This project is not made or endorsed by Ludeon Studios. It contains no game files. A build without the game uses the reference assemblies in `Krafs.Rimworld.Ref`, which are published with permission from Ludeon Studios.

## License

[MIT](LICENSE)
