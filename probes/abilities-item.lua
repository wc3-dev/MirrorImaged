-- What marks an ability as a hero's or an item's, and the levels read for an item's ability by its id and by its code: on the
-- carrier, added by code, taken off the carrier, and after a drop and a pick-up.
-- The calls are those of a part of the facts check's probe of 11-28, which the game's lines come from.
local function show(v) return v == nil and "nil" or tostring(v) end
local function lv(u, id) return GetUnitAbilityLevel(u, FourCC(id)) end
local function cc(id) return id > 0x20202020 and string.char((id >> 24) & 255, (id >> 16) & 255, (id >> 8) & 255, id & 255) or tostring(id) end
local spot = 0
local function make(id)
  spot = spot + 1
  return CreateUnit(Player(0), FourCC(id), (spot % 12) * 160 - 960, (spot // 12) * 160 - 800, 0)
end

local f = make("hfoo")
UnitAddAbility(f, FourCC("AHtb"))
UnitAddAbility(f, FourCC("AHad"))
local function hero(u, id) local a = BlzGetUnitAbility(u, FourCC(id)) return a and show(BlzGetAbilityBooleanField(a, ABILITY_BF_HERO_ABILITY)) or "nil" end
local p = make("Hpal")
out("HERO_ABILITY: Holy Light on Paladin " .. hero(p, "AHhb") .. ", Storm Bolt on footman " .. hero(f, "AHtb") .. ", Devotion Aura " .. hero(f, "AHad") .. ", Defend " .. hero(f, "Adef"))
local c = make("Hpal")
local item = CreateItem(FourCC("ratc"), 0, 0)
UnitAddItem(c, item)
local found
local list = {}
for i = 0, 11 do
  local ab = BlzGetUnitAbilityByIndex(c, i)
  if ab == nil then break end
  list[#list + 1] = cc(BlzGetAbilityId(ab))
  if BlzGetAbilityBooleanField(ab, ABILITY_BF_ITEM_ABILITY) then found = BlzGetAbilityId(ab) end
end
out("Paladin's abilities holding Claws of Attack: " .. table.concat(list, ",") .. " item ability " .. (found and cc(found) or "none"))
out("AItc on carrier level " .. lv(c, "AItc") .. " AIat level " .. lv(c, "AIat"))
found = found or FourCC("AItc")
local a = BlzGetUnitAbility(c, found)
out("carried: " .. (a and ("ITEM_ABILITY " .. show(BlzGetAbilityBooleanField(a, ABILITY_BF_ITEM_ABILITY))) or "nil") .. " level " .. GetUnitAbilityLevel(c, found))
local g = make("hfoo")
out("code-add " .. show(UnitAddAbility(g, found)))
local b = BlzGetUnitAbility(g, found)
out("code-added: " .. (b and show(BlzGetAbilityBooleanField(b, ABILITY_BF_ITEM_ABILITY)) or "nil"))
out("remove on carrier " .. show(UnitRemoveAbility(c, found)) .. " level " .. GetUnitAbilityLevel(c, found) .. " item held " .. show(UnitHasItem(c, item)))
UnitRemoveItem(c, item)
out("dropped level " .. GetUnitAbilityLevel(c, found))
UnitAddItem(c, item)
out("picked up level " .. GetUnitAbilityLevel(c, found))
done()
