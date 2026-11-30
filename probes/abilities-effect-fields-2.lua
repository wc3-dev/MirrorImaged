-- Holy Light's amount set to -100 on one Paladin's ability after it learned it, cast on a footman of its player at 300 life (decisions D930). On the
-- map with a computer. The game's lines come from the facts check of 2026-11-28/29 (3.0.1.24371, classic graphics): its script units-d-combat-fix,
-- unchanged, on the same map. Its lines start with the check's row, Units-95.
local P0 = Player(0)
local function f2(x) return string.format("%.2f", x) end
local pal = CreateUnit(P0, FourCC("Hpal"), 1500, -1500, 0)
local f = CreateUnit(P0, FourCC("hfoo"), 1560, -1500, 0)
SetWidgetLife(f, 300)
SelectHeroSkill(pal, FourCC("AHhb"))
out("Units-95 learn level " .. GetUnitAbilityLevel(pal, FourCC("AHhb")))
local ab = BlzGetUnitAbility(pal, FourCC("AHhb"))
out("Units-95 ability found " .. tostring(ab ~= nil))
if ab then
  out("Units-95 amount before " .. f2(BlzGetAbilityRealLevelField(ab, ABILITY_RLF_AMOUNT_HEALED_DAMAGED_HHB1, 0)))
  out("Units-95 set -100 " .. tostring(BlzSetAbilityRealLevelField(ab, ABILITY_RLF_AMOUNT_HEALED_DAMAGED_HHB1, 0, -100)) .. " read " .. f2(BlzGetAbilityRealLevelField(ab, ABILITY_RLF_AMOUNT_HEALED_DAMAGED_HHB1, 0)))
end
out("Units-95 cast " .. tostring(IssueTargetOrder(pal, "holybolt", f)))
TimerStart(CreateTimer(), 2, false, guard(function() out("Units-95 life after " .. f2(GetWidgetLife(f))) done() end))
