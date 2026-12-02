rb.assert(params.junkLabels ~= nil, "params.junkLabels is required.")

local dismissed = 0
local blockingLabels = ""
local blockingIds = ""

local letters = rb.call("rimworld/list_letters", {})
for i, letter in ipairs(letters.result.letters) do
  local junk = false
  for _, label in ipairs(params.junkLabels) do
    if letter.label == label then
      junk = true
    end
  end
  if junk then
    rb.call("rimworld/dismiss_letter", { letterId = letter.id })
    dismissed = dismissed + 1
  else
    blockingLabels = blockingLabels .. letter.label .. "; "
    blockingIds = blockingIds .. letter.id .. "; "
  end
end

return { dismissed = dismissed, blockingLabels = blockingLabels, blockingIds = blockingIds }
