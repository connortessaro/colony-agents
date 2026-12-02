rb.assert(params.patient ~= nil, "params.patient is required.")
rb.assert(params.rescuer ~= nil, "params.rescuer is required.")
rb.assert(params.x ~= nil, "params.x is required.")
rb.assert(params.z ~= nil, "params.z is required.")

local patientName = params.patient
local rescuerName = params.rescuer
local patientX = params.x
local patientZ = params.z

rb.call("rimworld/set_draft", { pawnName = rescuerName, drafted = false })
rb.call("rimworld/select_pawn", { pawnName = rescuerName })
rb.call("rimworld/jump_camera_to_cell", { x = patientX, z = patientZ })
rb.call("rimworld/jump_camera_to_cell", { x = patientX, z = patientZ })
rb.call("rimworld/right_click_cell", { x = patientX, z = patientZ })

local menu = rb.call("rimworld/get_context_menu_options", {})
local wanted = "Rescue " .. patientName
local chosen = nil
local seenLabels = ""
for i, option in ipairs(menu.result.options) do
  seenLabels = seenLabels .. option.label .. "; "
  if chosen == nil and option.label == wanted and (option.disabled or false) == false then
    chosen = option
  end
end
if chosen == nil then
  return { error = "no enabled '" .. wanted .. "' option", options = seenLabels }
end

rb.call("rimworld/execute_context_menu_option", { optionIndex = chosen.index })

return { executed = chosen.label }
