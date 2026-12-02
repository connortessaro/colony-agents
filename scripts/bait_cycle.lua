local thingId = params.thingId or "Thing_Muffalo119207"
local baitName = params.bait or "Tayz"
local otherName = params.other or "Smith"
local baitX = params.baitX or 85
local baitZ = params.baitZ or 130
local bedX = params.bedX or 120
local bedZ = params.bedZ or 114
local runMs = params.runMs or 4000

local ui = rb.call("rimworld/get_ui_state", {})
local menuWasOpen = ui.result.floatMenuOpen
if menuWasOpen == true then
  rb.call("rimworld/close_context_menu", {})
end

rb.call("rimworld/select_pawn", { pawnName = baitName })
rb.call("rimworld/jump_camera_to_cell", { x = baitX, z = baitZ })
rb.call("rimworld/jump_camera_to_cell", { x = baitX, z = baitZ })
rb.call("rimworld/right_click_cell", { x = baitX, z = baitZ })
local played = rb.call("rimworld/play_for", { durationMs = runMs, speed = 1 })

local muffalo = rb.call("rimworld/get_map_target_info", { thingId = thingId })
local muffaloX = muffalo.result.position.x
local muffaloZ = muffalo.result.position.z

local colonists = rb.call("rimworld/list_colonists", {})
local bait = nil
local other = nil
for i, c in ipairs(colonists.result.colonists) do
  if c.name == baitName then
    bait = c
  end
  if c.name == otherName then
    other = c
  end
end
rb.assert(bait ~= nil, "Bait colonist not found.")

local baitDx = bait.position.x - muffaloX
if baitDx < 0 then
  baitDx = -baitDx
end
local baitDz = bait.position.z - muffaloZ
if baitDz < 0 then
  baitDz = -baitDz
end

local bedDx = muffaloX - bedX
if bedDx < 0 then
  bedDx = -bedDx
end
local bedDz = muffaloZ - bedZ
if bedDz < 0 then
  bedDz = -bedDz
end

local otherText = otherName .. " not found"
if other ~= nil then
  otherText = otherName .. ": (" .. other.position.x .. "," .. other.position.z .. ") " .. other.job
end

return {
  menuWasOpen = menuWasOpen,
  ticks = played.result.advancedTicks,
  bait = baitName .. ": (" .. bait.position.x .. "," .. bait.position.z .. ") job=" .. bait.job,
  baitToMuffalo = baitDx + baitDz,
  muffalo = "(" .. muffaloX .. "," .. muffaloZ .. ") job=" .. muffalo.result.target.job,
  muffaloToBeds = bedDx + bedDz,
  other = otherText
}
