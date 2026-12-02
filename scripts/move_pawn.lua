rb.assert(params.pawnName ~= nil, "params.pawnName is required.")
rb.assert(params.x ~= nil, "params.x is required.")
rb.assert(params.z ~= nil, "params.z is required.")

local pawnName = params.pawnName
local targetX = params.x
local targetZ = params.z

rb.call("rimworld/set_draft", { pawnName = pawnName, drafted = true })
rb.call("rimworld/select_pawn", { pawnName = pawnName })
rb.call("rimworld/jump_camera_to_cell", { x = targetX, z = targetZ })
rb.call("rimworld/jump_camera_to_cell", { x = targetX, z = targetZ })
rb.call("rimworld/right_click_cell", { x = targetX, z = targetZ })

return { executed = "move", pawn = pawnName, x = targetX, z = targetZ }
