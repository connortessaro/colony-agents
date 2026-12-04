# RimWorld Colony

A RimWorld mod where AI models run the colony: one model orchestrates, and one model is the mind of each colonist. The words below are the ones Connor and the code use.

## Language

**Overseer**:
The model that orchestrates the colony: work, bills, zones, research, trade and drafting. It also tells the colonist-agents what they cannot sense themselves. Not built yet.
_Avoid_: player-agent, manager, the player

**Colonist-agent**:
The model that is one colonist's mind. It decides what that colonist does from moment to moment, the part the game's own pawn AI does today. There is one per colonist.
_Avoid_: pawn AI, brain, NPC

**Perception**:
Everything a colonist-agent can feel, see, hear and understand as its own colonist: body, needs, mood and thoughts, skills, relationships, gear, and what is in sight and earshot.
_Avoid_: view, state, vision

**Action**:
One thing a colonist-agent can choose to do: go to a cell, haul, eat, rest, flee, hunt, or keep going.
_Avoid_: command, order

**Hands**:
The code that carries out an action for a colonist. It refuses when the colonist cannot do it right now, and says why.
_Avoid_: control, automation, API calls
