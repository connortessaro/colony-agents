local colonists = rb.call("rimworld/list_colonists", {})
local roster = ""
for i, c in ipairs(colonists.result.colonists) do
  roster = roster .. c.name .. ": (" .. c.position.x .. "," .. c.position.z .. ") job=" .. c.job .. " drafted=" .. c.drafted .. " downed=" .. c.downed .. "; "
end

local watched = "no thingId given"
if params.thingId ~= nil then
  local target = rb.call("rimworld/get_map_target_info", { thingId = params.thingId })
  watched = target.result.label .. ": (" .. target.result.position.x .. "," .. target.result.position.z .. ") dead=" .. target.result.target.dead
end

local alerts = rb.call("rimworld/list_alerts", {})
local alertText = ""
for i, a in ipairs(alerts.result.alerts) do
  alertText = alertText .. a.priority .. ": " .. a.label .. " | "
end

return {
  roster = roster,
  watched = watched,
  alerts = alertText
}
