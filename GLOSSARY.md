# rw

`rw` is the command that an agent uses to read a RimWorld game, see what is wrong in the colony, and send checked calls to the game.

## The game

**Pawn**:
A person or animal on the map. Each pawn has an id, such as `Human997`.
_Avoid_: unit, character

**Colonist**:
A pawn of the player's colony.
_Avoid_: player pawn, settler

**Hostile**:
A pawn whose faction is at war with the colony.
_Avoid_: enemy, raider, when you mean every hostile pawn

**Hold area**:
An allowed area named `hold-` and a colonist id, which keeps that undrafted colonist inside one rectangle.
_Avoid_: safe zone, restriction

**Game call**:
One request that `rw` sends to the game server, such as `get_pawn`.
_Avoid_: tool call, request, when you mean one sent to the game

## What rw reports

**Snapshot**:
Everything `rw state` read from the game at one moment.
_Avoid_: game state, world

**Problem**:
Something wrong in the colony, with a rank and a fix line. Rank 1 is the most urgent.
_Avoid_: issue, alert, when you mean a ranked problem

**Fix line**:
The `fix:` text under a problem: a command to run or a step to take.
_Avoid_: hint, suggestion

**Argument problem**:
A wrong argument in a game call, such as an unknown name or a wrong type. It is not a colony problem.
_Avoid_: problem, when you mean an argument problem

## Two kinds of no

**Refusal by rw**:
`rw` sent nothing to the game, because the arguments were wrong or the order text matched no option or several. `rw` exits with code 2.
_Avoid_: error, failure

**Refusal by the game**:
The game received the call and answered no, with `ok: false` or an `error`. `rw` exits with code 1.
_Avoid_: error, rejection

## Parts of the code

**Reader**:
Code that makes game calls and turns each reply into plain values.
_Avoid_: fetcher, loader

**Rule**:
Code that looks at a snapshot and finds problems. It makes no game calls.
_Avoid_: check, detector

**Formatter**:
Code that turns plain values into the text that `rw` prints.
_Avoid_: renderer, printer

**Registry**:
One list, in one file, that names every item of one kind, such as every command.
_Avoid_: index, catalog

**Pin**:
A check that records what the code does now, so that a change can prove it changed nothing.
_Avoid_: snapshot test, golden file
