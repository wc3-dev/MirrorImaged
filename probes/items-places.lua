-- An item's charges and places: set far off and to a fraction, removed, carried (its carrier moved), picked up by a smart
-- order, and its player set while carried.
-- The calls, the places and the map (three slots, one a computer) are those of the facts check's probe of 11-28, which the
-- game's lines come from (there IssueTargetItemOrder, blizzard.j's name for IssueTargetOrder).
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
  local l = {}
  for _, n in ipairs({ "phea", "pman", "ratc", "wneg" }) do
    local i = CreateItem(id(n), 0, 0)
    l[#l + 1] = n .. " " .. GetItemCharges(i)
    if n == "phea" then
      l[#l + 1] = "owner " .. GetPlayerId(GetItemPlayer(i))
      SetItemCharges(i, 9)
      l[#l + 1] = "set9 " .. GetItemCharges(i)
      SetItemCharges(i, 0)
      l[#l + 1] = "set0 type " .. iid(i) .. " charges " .. GetItemCharges(i)
    end
  end
  out("" .. table.concat(l, "; "))
  local h = make("h", "Hpal", P0, 1300, -1500)
  SetWidgetLife(h, 300)
  local p = UnitAddItemById(h, id("phea"))
  SetItemCharges(p, 0)
  out("carried 0-charge use " .. tostring(UnitUseItem(h, p)) .. " life " .. GetWidgetLife(h))
  local s = CreateItem(id("ratc"), 1250, -1500)
  SetItemPosition(s, 2000, 2000)
  out("SetItemPosition far " .. math.floor(GetItemX(s)) .. "," .. math.floor(GetItemY(s)))
  SetItemPosition(s, 1111.3, -1222.7)
  out("SetItemPosition snap " .. GetItemX(s) .. "," .. GetItemY(s))
  local r = CreateItem(id("phea"), 0, 0)
  RemoveItem(r)
  out("removed type " .. GetItemTypeId(r) .. " charges " .. GetItemCharges(r) .. " x " .. GetItemX(r) .. " life " .. GetWidgetLife(r) .. " player " .. pid(GetItemPlayer(r)))
  local w = make("w", "Hpal", P0, 1000, -1000)
  local g = CreateItem(id("ratc"), 1000, -600)
  local before = GetItemX(g) .. "," .. GetItemY(g)
  UnitAddItem(w, g)
  SetUnitX(w, 1100) SetUnitY(w, -900)
  out("add from 400 away: item was " .. before .. " now " .. GetItemX(g) .. "," .. GetItemY(g) .. " hero " .. GetUnitX(w) .. "," .. GetUnitY(w))
  local w2 = make("w2", "Hpal", P0, 800, -1000)
  local g2 = CreateItem(id("ratc"), 900, -1000)
  IssueTargetOrder(w2, "smart", g2)
  TimerStart(CreateTimer(), 1.5, false, guard(function()
    out("walking pick-up: slots " .. slots(w2) .. " item " .. math.floor(GetItemX(g2)) .. "," .. math.floor(GetItemY(g2)) .. " hero " .. math.floor(GetUnitX(w2)) .. " owner " .. pid(GetItemPlayer(g2)))
    take()
    SetItemPlayer(g2, Player(2), true)
    out("SetItemPlayer carried " .. pid(GetItemPlayer(g2)) .. " events " .. #take() .. " slots " .. slots(w2))
  end))
end)
step(1.7, function() end)

run(1)
