-- The walks to drop an item at a place, to give it to a hero and to a Forest Troll, which has no inventory, and to pick one up: the answer,
-- the order events, the order it reads, and when, how near and where it comes about.
-- Each part has units of its own, 600 apart. An event's action reads the item's type, nothing else of it. About 4 s.
local P0 = Player(0)
local function id(s) return FourCC(s) end
local function tf(v) return v and "t" or "f" end
local function iid(i)
  if i == nil then return "nil" end
  local n = GetItemTypeId(i)
  return n == 0 and "0" or string.char(n >> 24 & 255, n >> 16 & 255, n >> 8 & 255, n & 255)
end
local function make(type, x, y) return CreateUnit(P0, id(type), x, y, 0) end
local clock = CreateTimer()
TimerStart(clock, 1000, false, nil)
local function at(time, f) TimerStart(CreateTimer(), time, false, guard(f)) end

local labels, logs, starts = {}, {}, {}
local events = {
  { "order", EVENT_PLAYER_UNIT_ISSUED_ORDER }, { "point", EVENT_PLAYER_UNIT_ISSUED_POINT_ORDER }, { "target", EVENT_PLAYER_UNIT_ISSUED_TARGET_ORDER },
  { "pick", EVENT_PLAYER_UNIT_PICKUP_ITEM }, { "drop", EVENT_PLAYER_UNIT_DROP_ITEM }, { "use", EVENT_PLAYER_UNIT_USE_ITEM },
}
for _, e in ipairs(events) do
  local t = CreateTrigger()
  TriggerRegisterPlayerUnitEvent(t, P0, e[2], nil)
  TriggerAddAction(t, guard(function()
    local u = GetTriggerUnit()
    local part = labels[GetHandleId(u)]
    if not part then return end
    local s = string.format("%s %s", part[2], e[1])
    if e[1] == "order" or e[1] == "point" or e[1] == "target" then s = s .. " " .. GetIssuedOrderId() else s = s .. " " .. iid(GetManipulatedItem()) end
    local log = logs[part[1]]
    log[#log + 1] = string.format("%s cur %d t %.2f x %.0f", s, GetUnitCurrentOrder(u), TimerGetElapsed(clock) - starts[part[1]], GetUnitX(u) - part[3])
  end))
end
-- Logs the unit's events under the part's name, its x counted from where it started
local function follow(part, name, u)
  labels[GetHandleId(u)] = { part, name, GetUnitX(u) }
  logs[part] = {}
  starts[part] = TimerGetElapsed(clock)
end
local function show(part)
  out(part .. ": " .. #logs[part] .. " events")
  for _, line in ipairs(logs[part]) do out("  " .. line) end
end
-- The answer, what had changed when the call returned, and the events and the item's place 3.5 s later
local function walk(part, u, item, call, x, y)
  local answer = call()
  out(string.format("%s: %s, has it %s, order %d, events inside %d", part, tf(answer), tf(UnitHasItem(u, item)), GetUnitCurrentOrder(u), #logs[part]))
  at(0.2, function() out(string.format("%s: 0.2 s later order %d", part, GetUnitCurrentOrder(u))) end)
  at(3.5, function()
    show(part)
    out(string.format("%s: has it %s, item at %.1f %.1f from the goal, order %d", part, tf(UnitHasItem(u, item)), GetItemX(item) - x, GetItemY(item) - y, GetUnitCurrentOrder(u)))
  end)
end
local function carrier(part, x, y)
  local h = make("Hpal", x, y)
  local i = UnitAddItemById(h, id("ratc"))
  follow(part, "h", h)
  return h, i
end

local h, i = carrier("drop at 50", -1900, 1800)
walk("drop at 50", h, i, function() return UnitDropItemPoint(h, i, -1850, 1800) end, -1850, 1800)
local h2, i2 = carrier("drop at 600", -1900, 1200)
walk("drop at 600", h2, i2, function() return UnitDropItemPoint(h2, i2, -1300, 1200) end, -1300, 1200)
local h3, i3 = carrier("give at 600", -1900, 600)
local to = make("Hpal", -1300, 600)
labels[GetHandleId(to)] = { "give at 600", "to", -1300 }
walk("give at 600", h3, i3, function() return UnitDropItemTarget(h3, i3, to) end, -1300, 600)
local h4, i4 = carrier("give to a troll", -1900, 0)
local troll = make("nfor", -1300, 0)
walk("give to a troll", h4, i4, function() return UnitDropItemTarget(h4, i4, troll) end, -1300, 0)

local function pickup(part, x, y, away)
  local p = make("Hpal", x, y)
  local item = CreateItem(id("ratc"), x + away, y)
  follow(part, "h", p)
  walk(part, p, item, function() return IssueTargetOrder(p, "smart", item) end, x + away, y)
end
pickup("pick up at 100", -1900, -600, 100)
pickup("pick up at 600", -1900, -1200, 600)

at(4, done)
