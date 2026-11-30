-- Inventories: adding an item to a unit with no inventory, to a hero, again to the hero that has it, to a full hero and to
-- another unit's, the slot it takes, taking it out and where it lies then, and the natives that make the item.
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
local function near(x, y, r)
  local n = 0
  EnumItemsInRect(Rect(x - r, y - r, x + r, y + r), nil, function() n = n + 1 end)
  return n
end

step(0.1, function()
  local h = make("h", "Hpal", P0, -1500, -1500)
  local f = make("f", "hfoo", P0, -1400, -1500)
  local g1 = CreateItem(id("phea"), -1400, -1450)
  out("footman no inventory " .. tostring(UnitAddItem(f, g1)) .. " events " .. #take() .. " item still " .. tostring(IsItemOwned(g1)))
  local it = CreateItem(id("ratc"), -1500, -1450)
  local r = UnitAddItem(h, it)
  local e = take()
  out("hero add " .. tostring(r) .. " " .. table.concat(e, "|") .. " slots " .. slots(h))
  r = UnitAddItem(h, it)
  out("re-give " .. tostring(r) .. " " .. table.concat(take(), "|") .. " slots " .. slots(h))
  local it2 = UnitAddItemById(h, id("rag1"))
  local it3 = UnitAddItemById(h, id("rin1"))
  take()
  UnitRemoveItem(h, it2)
  out("remove " .. table.concat(take(), "|") .. " slots " .. slots(h) .. " item at " .. math.floor(GetItemX(it2)) .. "," .. math.floor(GetItemY(it2)) .. " hero " .. math.floor(GetUnitX(h)) .. "," .. math.floor(GetUnitY(h)))
  local ng = CreateItem(id("phea"), -1300, -1450)
  UnitRemoveItem(h, ng)
  out("remove ground item events " .. #take())
  UnitAddItem(h, CreateItem(id("modt"), -1400, -1400))
  out("freed slot fills first " .. slots(h))
  take()
  UnitDropItemSlot(h, UnitItemInSlot(h, 0), 3)
  out("UnitDropItemSlot events " .. #take() .. " slots " .. slots(h))
  for _, n in ipairs({ "pman", "ankh", "stwp", "ckng", "bgst", "belv", "tdex" }) do UnitAddItemById(h, id(n)) end
  take()
  local before = near(-1500, -1500, 400)
  local full = UnitAddItem(h, g1)
  out("full hero add " .. tostring(full) .. " events " .. #take() .. " item on ground " .. tostring(not IsItemOwned(g1)))
  local ret = UnitAddItemById(h, id("phea"))
  out("full hero ById " .. show(ret) .. " events " .. #take() .. " items near before " .. before .. " after " .. near(-1500, -1500, 400))
  take()
  local h2 = make("h2", "Hpal", P0, -1500, -1300)
  local ret2 = UnitAddItemById(h2, id("phea"))
  out("empty hero ById " .. table.concat(take(), "|") .. " slots " .. slots(h2) .. " vis " .. tostring(IsItemVisible(ret2)) .. " has " .. tostring(UnitHasItem(h2, ret2)) .. " at " .. math.floor(GetItemX(ret2)) .. "," .. math.floor(GetItemY(ret2)) .. " listed " .. near(-1500, -1300, 20))
  local s3 = UnitAddItemToSlotById(h2, id("ratc"), 3)
  out("to slot 3 " .. show(s3 ~= nil) .. " " .. table.concat(take(), "|") .. " slots " .. slots(h2))
  local x = UnitItemInSlot(h2, 3)
  out("DropItemSlot own slot " .. tostring(UnitDropItemSlot(h2, x, 3)) .. " to slot 1 " .. tostring(UnitDropItemSlot(h2, x, 1)) .. " onto taken " .. tostring(UnitDropItemSlot(h2, x, 0)) .. " slots " .. slots(h2) .. " events " .. #take())
  UnitRemoveItem(h2, ret2)
  out("removed from slot: visible " .. tostring(IsItemVisible(ret2)) .. " listed " .. near(math.floor(GetItemX(ret2)), math.floor(GetItemY(ret2)), 80) .. " owned " .. tostring(IsItemOwned(ret2)))
  take()
  local a, b = make("a", "Hpal", P0, -1300, -1300), make("b", "Hpal", P0, -1200, -1300)
  local fb = make("fb", "hfoo", P0, -1100, -1300)
  local held = UnitAddItemById(a, id("ratc"))
  take()
  local moved = UnitAddItem(b, held)
  out("moved " .. tostring(moved) .. " " .. table.concat(take(), "|") .. " a " .. slots(a) .. " b " .. slots(b) .. " item at " .. math.floor(GetItemX(held)) .. "," .. math.floor(GetItemY(held)))
  local moved2 = UnitAddItem(fb, held)
  out("to footman " .. tostring(moved2) .. " " .. #take() .. " b " .. slots(b))
  for _, n in ipairs({ "pman", "ankh", "stwp", "ckng", "bgst" }) do UnitAddItemById(a, id(n)) end
  UnitAddItemById(a, id("belv"))
  UnitAddItemById(a, id("tdex"))
  take()
  out("to full hero " .. tostring(UnitAddItem(a, held)) .. " " .. #take() .. " b " .. slots(b))
end)

run(1)
