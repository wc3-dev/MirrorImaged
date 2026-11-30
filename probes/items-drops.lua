-- What a unit drops as it dies or is removed: a footman with Backpack killed and killed by damage, a Forest Troll given an
-- inventory and a Paladin killed, and a Paladin removed.
-- The calls, the places and the map (three slots, one a computer) are those of the facts check's probe of 11-28, which the
-- game's lines come from.
local P0, P1 = Player(0), Player(1)
local function pid(p) return p == nil and "nil" or tostring(GetPlayerId(p)) end
local function show(v) return v == nil and "nil" or tostring(v) end
local function id(s) return FourCC(s) end
local function iid(i)
  if i == nil then return "nil" end
  local n = GetItemTypeId(i)
  if n == 0 then return "0" end
  return string.char(n >> 24 & 255, n >> 16 & 255, n >> 8 & 255, n & 255)
end
local function slots(u)
  local s = {}
  for i = 0, 5 do s[#s + 1] = iid(UnitItemInSlot(u, i)) end
  return table.concat(s, ",")
end
local labels, made, log = {}, {}, {}
local function lab(h) return h == nil and "nil" or labels[GetHandleId(h)] or "?" end
local function make(label, type, owner, x, y)
  local u = CreateUnit(owner or P0, id(type), x, y, 0)
  made[#made + 1] = u
  labels[GetHandleId(u)] = label
  return u
end
local function take()
  local s = log
  log = {}
  return s
end

-- One logger for the orders, deaths, casts and item events; in an item event it reads only the item's type
local events, names = {}, {}
local function ev(e, name)
  events[#events + 1] = e
  names[GetHandleId(e)] = name
end
ev(EVENT_PLAYER_UNIT_ISSUED_ORDER, "O") ev(EVENT_PLAYER_UNIT_ISSUED_POINT_ORDER, "OP") ev(EVENT_PLAYER_UNIT_ISSUED_TARGET_ORDER, "OT")
ev(EVENT_PLAYER_UNIT_DEATH, "death")
ev(EVENT_PLAYER_UNIT_SPELL_CHANNEL, "chan") ev(EVENT_PLAYER_UNIT_SPELL_CAST, "cast") ev(EVENT_PLAYER_UNIT_SPELL_EFFECT, "eff")
ev(EVENT_PLAYER_UNIT_SPELL_FINISH, "fin") ev(EVENT_PLAYER_UNIT_SPELL_ENDCAST, "end")
ev(EVENT_PLAYER_UNIT_PICKUP_ITEM, "pick") ev(EVENT_PLAYER_UNIT_DROP_ITEM, "drop") ev(EVENT_PLAYER_UNIT_USE_ITEM, "use")
local logger = CreateTrigger()
for _, p in ipairs({ P0, P1, Player(PLAYER_NEUTRAL_PASSIVE), Player(PLAYER_NEUTRAL_AGGRESSIVE) }) do
  for _, e in ipairs(events) do TriggerRegisterPlayerUnitEvent(logger, p, e, nil) end
end
TriggerAddAction(logger, function()
  local name = names[GetHandleId(GetTriggerEventId())]
  local u = GetTriggerUnit()
  local s = lab(u) .. " " .. name
  if name == "O" or name == "OP" or name == "OT" then
    local o = GetIssuedOrderId()
    s = s .. " " .. show(OrderId2String(o)) .. "(" .. o .. ")"
    if name == "OP" then s = s .. " pt " .. math.floor(GetOrderPointX() + 0.5) .. "," .. math.floor(GetOrderPointY() + 0.5) end
    if name == "OT" then s = s .. " tgt " .. lab(GetOrderTargetUnit()) .. " pt " .. GetOrderPointX() .. "," .. GetOrderPointY() end
    if name == "O" then s = s .. " pt " .. GetOrderPointX() .. "," .. GetOrderPointY() end
    s = s .. " cur " .. GetUnitCurrentOrder(u) .. " n " .. BlzGetUnitOrderCount(u)
  elseif name == "death" then
    s = s .. " killing " .. lab(GetKillingUnit()) .. " dying " .. lab(GetDyingUnit())
  elseif name == "pick" or name == "drop" or name == "use" then
    s = s .. " item " .. iid(GetManipulatedItem())
  else
    s = s .. " cur " .. GetUnitCurrentOrder(u)
  end
  log[#log + 1] = s
end)

-- Every step runs alone, with the units of the one before gone
local steps = {}
local function step(wait, f) steps[#steps + 1] = { wait, f } end
local function run(i)
  if i > #steps then done() return end
  TimerStart(CreateTimer(), steps[i][1], false, guard(function()
    for _, u in ipairs(made) do RemoveUnit(u) end
    made = {}
    TimerStart(CreateTimer(), 0.25, false, guard(function()
      take()
      steps[i][2]()
      run(i + 1)
    end))
  end))
end

step(0.1, function()
  local r = SetPlayerTechResearched(P0, id("Rhpm"), 1)
  local f = make("f", "hfoo", P0, 0, -1500)
  UnitAddAbility(f, id("Aihn"))
  out("size " .. UnitInventorySize(f) .. " Aihn " .. GetUnitAbilityLevel(f, id("Aihn")))
  local i1 = UnitAddItemById(f, id("phea"))
  local i2 = UnitAddItemById(f, id("ratc"))
  out("slots " .. slots(f) .. " DROP_ITEMS_ON_DEATH " .. tostring(BlzGetAbilityBooleanLevelField(BlzGetUnitAbility(f, id("Aihn")), ABILITY_BF_DROP_ITEMS_ON_DEATH, 0)))
  take()
  KillUnit(f)
  out("KillUnit events " .. table.concat(take(), "|"))
  out("after: has " .. tostring(UnitHasItem(f, i1)) .. " owned " .. tostring(IsItemOwned(i1)) .. " at " .. math.floor(GetItemX(i1)) .. "," .. math.floor(GetItemY(i1)))
  local f2 = make("f2", "hfoo", P0, 300, -1500)
  UnitAddAbility(f2, id("Aihn"))
  local j = UnitAddItemById(f2, id("phea"))
  take()
  UnitDamageTarget(make("src", "hfoo", P1, 400, -1500), f2, 10000, true, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL, WEAPON_TYPE_WHOKNOWS)
  out("damage kill events " .. table.concat(take(), "|"))
  local t = make("t", "nfor", P0, 600, -1500)
  UnitAddAbility(t, id("AInv"))
  local ti = UnitAddItemById(t, id("phea"))
  take()
  KillUnit(t)
  out("troll AInv killed events " .. #take() .. " has " .. tostring(UnitHasItem(t, ti)) .. " drop field " .. tostring(BlzGetAbilityBooleanLevelField(BlzGetUnitAbility(t, id("AInv")), ABILITY_BF_DROP_ITEMS_ON_DEATH, 0)))
  local hp = make("hp", "Hpal", P0, 800, -1500)
  UnitAddItemById(hp, id("phea"))
  take()
  KillUnit(hp)
  out("paladin killed events " .. #take())
  local rm = make("rm", "Hpal", P0, 1000, -1500)
  UnitAddItemById(rm, id("phea"))
  take()
  RemoveUnit(rm)
  TimerStart(CreateTimer(), 0.1, false, guard(function() out("RemoveUnit hero events later " .. table.concat(take(), "|")) end))
end)
step(0.3, function() end)

run(1)
