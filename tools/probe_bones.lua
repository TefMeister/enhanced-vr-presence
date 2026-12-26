-- probe_bones.lua (EVP test, 2026-12-26): Ethan's joint places (world, mm) and local scales, for the Body tab's checks.
local v = rawget(_G, "re8vr"); local p = v and v.player; if not p then return "no player" end
local tf = p:call("get_Transform"); local out = {}
for _, n in ipairs({ "L_Shoulder", "L_UpperArm", "L_Forearm", "L_Hand", "L_MiddleF1", "L_MiddleF3", "R_Shoulder", "R_UpperArm", "R_Forearm", "R_Hand", "R_MiddleF1", "L_Thigh", "L_Shin", "L_Foot", "Spine_2" }) do
  local j = tf:call("getJointByName", n)
  if j then local q = j:call("get_Position"); local s = j:call("get_LocalScale")
    out[#out + 1] = string.format("%s %.2f %.2f %.2f %.4f %.4f %.4f", n, q.x * 1000, q.y * 1000, q.z * 1000, s.x, s.y, s.z) end
end
return table.concat(out, "\n")
