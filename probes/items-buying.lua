-- Buying from a shop made well into the game, just after it was made, with its goods added in the same instant, and with six full
-- slots, also by a hero given the bag's abilities, which this map's data doesn't have.
-- The calls, the places and the map (three slots, one a computer) are those of the facts check's probe of 11-28, which the
-- game's lines come from. Its other parts ran first, so this one starts 15 s into the game.
local P0 = Player(0)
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
local made, log = {}, {}
local function make(label, type, owner, x, y)
  local u = CreateUnit(owner or P0, id(type), x, y, 0)
  made[#made + 1] = u
  return u
end
local function take()
  local s = log
  log = {}
  return s
end
local P0g = function() return GetPlayerState(P0, PLAYER_STATE_RESOURCE_GOLD) end
SetPlayerState(P0, PLAYER_STATE_RESOURCE_GOLD, 5000)
SetPlayerState(P0, PLAYER_STATE_RESOURCE_FOOD_CAP, 50)
local names = {}
local logger = CreateTrigger()
for _, e in ipairs({ { "sell", EVENT_PLAYER_UNIT_SELL_ITEM }, { "pick", EVENT_PLAYER_UNIT_PICKUP_ITEM }, { "drop", EVENT_PLAYER_UNIT_DROP_ITEM } }) do
  names[GetHandleId(e[2])] = e[1]
  for _, p in ipairs({ P0, Player(1), Player(PLAYER_NEUTRAL_PASSIVE), Player(PLAYER_NEUTRAL_AGGRESSIVE) }) do TriggerRegisterPlayerUnitEvent(logger, p, e[2], nil) end
end
TriggerAddAction(logger, function() log[#log + 1] = names[GetHandleId(GetTriggerEventId())] end)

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

step(15, function() end)
local PASS = Player(PLAYER_NEUTRAL_PASSIVE)
local function buy(shop, item) return IssueNeutralImmediateOrderById(P0, shop, item) end
step(0.1, function()
  local shop = make("shop", "nmrk", PASS, 1000, 1000)
  AddItemToStock(shop, id("ratc"), 2, 1)
  AddItemToStock(shop, id("phea"), 1, 1)
  local h = make("h", "Hpal", P0, 1100, 1000)
  local k = make("k", "Hpal", P0, 1100, 900)
  local sellP, sellN = {}, {}
  local tp, tn = CreateTrigger(), CreateTrigger()
  TriggerRegisterPlayerUnitEvent(tp, P0, EVENT_PLAYER_UNIT_SELL_ITEM, nil)
  TriggerRegisterPlayerUnitEvent(tn, PASS, EVENT_PLAYER_UNIT_SELL_ITEM, nil)
  TriggerAddAction(tp, function() sellP[#sellP + 1] = "p0" end)
  TriggerAddAction(tn, function() sellN[#sellN + 1] = "neutral" end)
  TimerStart(CreateTimer(), 0.5, false, guard(function()
    local r05 = buy(shop, id("phea"))
    out("buy 0.5 s after the shop was made " .. tostring(r05) .. " events " .. #take())
    local g0 = P0g()
    TimerStart(CreateTimer(), 0.35, false, guard(function()
      local got = buy(shop, id("ratc"))
      local ev = take()
      out("buy at 0.85 s " .. tostring(got) .. " " .. table.concat(ev, "|") .. " fired for " .. table.concat(sellP, ",") .. "/" .. table.concat(sellN, ","))
      out("gold taken " .. (g0 - P0g()) .. " slots " .. slots(h) .. " " .. slots(k))
      out("out of stock " .. tostring(buy(shop, id("ratc"))) .. " " .. tostring(buy(shop, id("ratc"))) .. " events " .. #take())
      for _, n in ipairs({ "pman", "ankh", "stwp", "ckng", "bgst" }) do UnitAddItemById(h, id(n)) end
      take()
      local fullbuy = buy(shop, id("phea"))
      out("buy with six slots full, no bag " .. tostring(fullbuy) .. " events " .. #take())
    end))
  end))
end)
step(1.6, function() end)
step(0.1, function()
  local shop = make("shop", "nmrk", PASS, 1000, -1000)
  local h = make("h", "Hpal", P0, 1100, -1000)
  UnitAddAbility(h, id("AEqu"))
  UnitAddAbility(h, id("AIni"))
  AddItemToStock(shop, id("phea"), 3, 1)
  for _, n in ipairs({ "pman", "ankh", "stwp", "ckng", "bgst", "belv" }) do UnitAddItemById(h, id(n)) end
  TimerStart(CreateTimer(), 1.2, false, guard(function()
    take()
    local r = buy(shop, id("phea"))
    local ev = take()
    out("buy with bag, six full " .. tostring(r) .. " " .. table.concat(ev, "|") .. " inv " .. UnitInventorySize(h) .. " slot6 " .. show(UnitItemInSlot(h, 6)) .. " ext " .. BlzUnitExtendedInventorySize(h))
  end))
end)
step(1.5, function() end)

run(1)
