local bursts = params.bursts or 3
local durationMs = params.durationMs or 9000
local speed = params.speed or 1
local scanX = params.scanX or 128
local scanZ = params.scanZ or 106
local scanW = params.scanW or 12
local scanH = params.scanH or 14

local i = 0
local jobs = ""
while i < bursts do
  i = i + 1
  rb.call("rimworld/play_for", { durationMs = durationMs, speed = speed })
  local colonists = rb.call("rimworld/list_colonists", {})
  local list = colonists.result.colonists
  jobs = ""
  for k, c in ipairs(list) do
    jobs = jobs .. c.name .. "=" .. c.job .. " "
  end
  rb.print("burst", i)
  rb.print("jobs", jobs)
end

local colonists = rb.call("rimworld/list_colonists", {})
local list = colonists.result.colonists
local people = ""
for k, c in ipairs(list) do
  people = people .. c.name .. "(" .. c.job .. " downed:" .. c.downed .. ") "
end

local alerts = rb.call("rimworld/list_alerts", {})
local alertList = alerts.result.alerts
local alertSummary = ""
for k, a in ipairs(alertList) do
  alertSummary = alertSummary .. a.priority .. ":" .. a.label .. "; "
end

local letters = rb.call("rimworld/list_letters", {})
local letterList = letters.result.letters
local letterSummary = ""
for k, l in ipairs(letterList) do
  letterSummary = letterSummary .. l.label .. "; "
end

local scan = rb.call("rimworld/get_cells_info", { x = scanX, z = scanZ, width = scanW, height = scanH })
local foodDefNames = ""
local foodLabels = ""
for k, cell in ipairs(scan.result.cells) do
  if cell.thingCount > 0 then
    for j, thing in ipairs(cell.things) do
      foodDefNames = foodDefNames .. thing.defName .. "; "
      foodLabels = foodLabels .. thing.label .. "; "
    end
  end
end

return {
  bursts = bursts,
  people = people,
  alerts = alertSummary,
  letters = letterSummary,
  foodDefNames = foodDefNames,
  foodLabels = foodLabels
}
