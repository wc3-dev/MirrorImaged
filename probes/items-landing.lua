-- Where several items let go at one place lie: six taken out one after another by UnitRemoveItem, one alone as a control, and the two of a
-- footman with Backpack killed, twice. Each place is 800 from the next. No events are read. Under 1 s.
local P0 = Player(0)
local function id(s) return FourCC(s) end
local function iid(i)
  if i == nil then return "nil" end
  local n = GetItemTypeId(i)
  return n == 0 and "0" or string.char(n >> 24 & 255, n >> 16 & 255, n >> 8 & 255, n & 255)
end
local function make(type, x, y) return CreateUnit(P0, id(type), x, y, 0) end
-- Several items let go at one place
local function places(label, x, y, items)
  local s = {}
  for k, item in ipairs(items) do s[k] = string.format("%s %.1f %.1f", iid(item), GetItemX(item) - x, GetItemY(item) - y) end
  out(label .. ": " .. table.concat(s, ", "))
end
local types = { "ratc", "rag1", "rin1", "rst1", "rde1", "bgst" }
local r = make("Hpal", 500, 1000)
local rx, ry = GetUnitX(r), GetUnitY(r)
local items = {}
for k, n in ipairs(types) do items[k] = UnitAddItemById(r, id(n)) end
for _, item in ipairs(items) do UnitRemoveItem(r, item) end
places("removed one after another", rx, ry, items)
SetPlayerTechResearched(P0, id("Rhpm"), 1)
for k, spot in ipairs({ { 500, 300 }, { 1300, 300 } }) do
  local f = make("hfoo", spot[1], spot[2])
  local fx, fy = GetUnitX(f), GetUnitY(f)
  local two = { UnitAddItemById(f, id("phea")), UnitAddItemById(f, id("ratc")) }
  KillUnit(f)
  places("killed footman " .. k, fx, fy, two)
end

local one = make("Hpal", -800, 300)
local alone = UnitAddItemById(one, id("ratc"))
UnitRemoveItem(one, alone)
places("one alone", GetUnitX(one), GetUnitY(one), { alone })

done()
