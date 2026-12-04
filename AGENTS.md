# Agent rules for this repo

## Tests on model-facing text

Model-facing text is this mod's output: the pawn prompt, the overseer prompt, and every action result the model reads. Test it the way you test an API's response body. Assert the facts the model needs, such as the cause a refusal names, a cell, or a count, and let the rest of the wording change freely.

Connor's rule "Write no test that reads CSS, markup or copy as text" covers everything else.
