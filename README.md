# Colony Agents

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

More detail: [architecture](docs/ARCHITECTURE.md), [vision and release plan](docs/VISION.md), [what works today](docs/CAPABILITIES.md).

## Status

Work in progress. [docs/CAPABILITIES.md](docs/CAPABILITIES.md) lists each capability as implemented, partial, missing, or unverified, with links to the source. The older overseer mode, where one model plays the whole colony, is still in the code and is being removed.

## Build and test

You need:

- RimWorld 1.7, installed through Steam on macOS. The project reads the game's `Assembly-CSharp.dll` from the install folder. If yours is elsewhere, pass `-p:Managed="/path/to/RimWorld.app/Contents/MacOS"` to `dotnet build`.
- The .NET 10 SDK.
- [uv](https://docs.astral.sh/uv/) for the Python tests.

```sh
mods/ColonyAgents/build.sh
```

This builds the mod into `mods/ColonyAgents/1.7/Assemblies/` and runs the C# and Python tests.

## Install and run

1. Put (or symlink) the `mods/ColonyAgents` folder in RimWorld's `Mods` folder.
2. Create `~/.colony-agents.conf` with a model that speaks the OpenAI chat completions format:

   ```text
   baseUrl=https://your-provider.example/v1
   apiKey=your-key
   model=your-model-name
   ```

3. In RimWorld, open Options, Mod Settings, Colony Agents, and turn on **Let AI minds play the colonists**. It is off by default.

Between routine calls a mind waits 10 seconds, growing to 30 while nothing changes, and it wakes early when something happens to its colonist. A limit on calls per colonist per in-game day turns the minds off when it is reached.

## Layout

| Path | What is in it |
| --- | --- |
| `mods/ColonyAgents/Source/ColonyAgents.Core` | Rules and prompt text with no RimWorld dependency, so they can be tested alone |
| `mods/ColonyAgents/Source/ColonyAgents.Game` | The part that talks to RimWorld: minds, wakes, model calls, turning actions into jobs |
| `mods/ColonyAgents/Tests` | C# tests for Core |
| `scripts` | A runner that drives a live game for several in-game days, plus evaluation and viewer tools |
| `docs` | Vision, architecture, capabilities |

## Not affiliated

RimWorld is a trademark of Ludeon Studios. This project is not made or endorsed by Ludeon Studios. It contains no game files, and building it needs your own copy of the game.

## License

[MIT](LICENSE)
