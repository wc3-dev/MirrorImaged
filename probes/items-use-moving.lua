-- What using a potion does to the order a hero had: the order and the order events, and how far it goes in the half second after, for a hero on
-- its way, one on its way that uses nothing and one that stands still.
-- Each hero is 600 from the next. An event's action reads the item's type, nothing else of it. About 2 s.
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
local function part(name, y, moves, uses)
  local h = make("Hpal", 0, y)
  SetWidgetLife(h, 300)
  local potion = UnitAddItemById(h, id("phea"))
  follow(name, "h", h)
  if moves then IssuePointOrder(h, "move", 1500, y) end
  at(1, function()
    local x = GetUnitX(h)
    local used = uses and UnitUseItem(h, potion)
    out(string.format("%s: used %s, order %d, going %s", name, tf(used), GetUnitCurrentOrder(h), tf(x > 100)))
    at(0.5, function()
      show(name)
      out(string.format("%s: 0.5 s later order %d, %.0f farther", name, GetUnitCurrentOrder(h), GetUnitX(h) - x))
    end)
  end)
end
part("on its way", 1200, true, true)
part("on its way, no potion", 600, true, false)
part("standing", 0, false, true)

at(2, done)
