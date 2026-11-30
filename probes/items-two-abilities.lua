-- Using an item with two active abilities, copies of Item Heal/Mana Regain (500/200, A008) and of Item Permanent Life Gain (+100, A009), in
-- either order (I000 and I001), and one with the heal alone (I002), also at full life and mana: the answer, the channel and effect events
-- and the life and mana up to 2 s later.
-- The calls, the places, the map (three slots, one a computer) and the objects are those of a part of the facts check's probe of 11-28,
-- which the game's lines come from.
local P0 = Player(0)
local function o(s) out(s) end
local function at(s, f) TimerStart(CreateTimer(), s, false, guard(f)) end
local function tf(v) return v and "t" or "f" end
local function cc(id) return string.char((id >> 24) & 255, (id >> 16) & 255, (id >> 8) & 255, id & 255) end

for k, row in ipairs({ { "I000", "heal then life gain" }, { "I001", "life gain then heal" }, { "I002", "heal alone" } }) do
  local h = CreateUnit(P0, FourCC("Hpal"), 1500, -1500 + 200 * k, 0)
  SetUnitState(h, UNIT_STATE_LIFE, 300)
  SetUnitState(h, UNIT_STATE_MANA, 100)
  local it = CreateItem(FourCC(row[1]), 1500, -1500 + 200 * k)
  UnitAddItem(h, it)
  local evs = {}
  local tr = CreateTrigger()
  TriggerRegisterUnitEvent(tr, h, EVENT_UNIT_SPELL_EFFECT)
  TriggerRegisterUnitEvent(tr, h, EVENT_UNIT_SPELL_CHANNEL)
  TriggerAddAction(tr, guard(function() evs[#evs + 1] = cc(GetSpellAbilityId()) end))
  local function st() return string.format("life %.0f/%.0f mana %.0f/%.0f", GetUnitState(h, UNIT_STATE_LIFE), BlzGetUnitMaxHP(h), GetUnitState(h, UNIT_STATE_MANA), BlzGetUnitMaxMana(h)) end
  o(row[1] .. " " .. row[2] .. " has item " .. tf(UnitHasItem(h, it)) .. " before: " .. st())
  o(row[1] .. " use " .. tf(UnitUseItem(h, it)))
  for _, w in ipairs({ 0, 0.5, 1, 2 }) do
    at(w, function() o(row[1] .. " +" .. w .. " s: " .. st() .. " events " .. table.concat(evs, ",") .. " item charges " .. tostring(GetItemCharges(it))) end)
  end
  if row[1] == "I002" then
    local h2 = CreateUnit(P0, FourCC("Hpal"), 1700, -1500 + 200 * k, 0)
    local it2 = CreateItem(FourCC("I002"), 1700, -1500 + 200 * k)
    UnitAddItem(h2, it2)
    o("I002 at full life and mana: use " .. tf(UnitUseItem(h2, it2)))
  end
end
at(2.5, done)
