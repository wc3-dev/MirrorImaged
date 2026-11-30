-- How soon after it is made a neutral shop sells its own goods and added ones (standard data), for shops made at the game's start, at 8 s and
-- at 8.7 s, and whether another buy is taken in the same instant as the first one taken and 0.1 s later. A buy is tried every 0.05 s.
-- Every shop has a hero of its own beside it, and the next is 1,500 or more away. About 17 s.
local P0, PASS, HOST = Player(0), Player(PLAYER_NEUTRAL_PASSIVE), Player(PLAYER_NEUTRAL_AGGRESSIVE)
SetPlayerState(P0, PLAYER_STATE_RESOURCE_GOLD, 900000)
SetPlayerState(P0, PLAYER_STATE_RESOURCE_LUMBER, 900000)
SetPlayerState(P0, PLAYER_STATE_RESOURCE_FOOD_CAP, 100)
local function id(s) return FourCC(s) end
local function tf(v) return v and "t" or "f" end
local function iid(i)
  if i == nil then return "nil" end
  local n = GetItemTypeId(i)
  return n == 0 and "0" or string.char(n >> 24 & 255, n >> 16 & 255, n >> 8 & 255, n & 255)
end
local function gold() return GetPlayerState(P0, PLAYER_STATE_RESOURCE_GOLD) end
local function buy(shop, what) return IssueNeutralImmediateOrderById(P0, shop, id(what)) end
local function count(u)
  local n = 0
  for i = 0, UnitInventorySize(u) - 1 do if UnitItemInSlot(u, i) then n = n + 1 end end
  return n
end
local function empty(u)
  for i = 0, 5 do
    local held = UnitItemInSlot(u, i)
    if held then RemoveItem(held) end
  end
end
local clock = CreateTimer()
TimerStart(clock, 1000, false, nil)
local function now() return TimerGetElapsed(clock) end
local made = {}
local function make(type, owner, x, y)
  local u = CreateUnit(owner, id(type), x, y, 0)
  made[#made + 1] = u
  return u
end
local function clear()
  for _, u in ipairs(made) do RemoveUnit(u) end
  made = {}
end
local function at(time, f) TimerStart(CreateTimer(), time, false, guard(f)) end

-- The first buy of the good that is taken, tried every 0.05 s, as the time since the shop was made, and whether another is taken in the same instant
-- and 0.1 s later
local function first(label, shop, hero, good, from)
  local tries = 0
  local t = CreateTimer()
  TimerStart(t, 0.05, true, guard(function()
    tries = tries + 1
    if buy(shop, good) then
      PauseTimer(t)
      local when = now() - from
      local again = buy(shop, good)
      at(0.1, function()
        out(string.format("%s %s: first bought %.2f s after the shop was made, again at once %s, 0.1 s later %s", label, good, when, tf(again), tf(buy(shop, good))))
        empty(hero)
      end)
    elseif tries == 90 then
      PauseTimer(t)
      out(label .. " " .. good .. ": not bought in 4.5 s")
    end
  end))
end
local function opening(label, x, y, type, owner, good, delay)
  local from = now()
  local shop = make(type, owner, x, y)
  local hero = make("Hpal", P0, x + 100, y)
  if delay == nil then
    first(label, shop, hero, good, from)
  elseif delay == 0 then
    AddItemToStock(shop, id(good), 9, 9)
    first(label, shop, hero, good, from)
  else
    at(delay, function()
      AddItemToStock(shop, id(good), 9, 9)
      first(label, shop, hero, good, from)
    end)
  end
end

opening("start, own good,", -1500, -1500, "ngme", PASS, "bspd")
opening("start, added at once,", 0, -1500, "nmrk", HOST, "ratc", 0)
opening("start, passive, added at once,", 1500, -1500, "nmrk", PASS, "ratc", 0)

at(7, clear)
at(8, function()
  opening("8 s, own good,", -1500, -1500, "ngme", PASS, "bspd")
  opening("8 s, added at once,", 0, -1500, "nmrk", HOST, "ratc", 0)
  opening("8 s, added 1 s later,", 1500, -1500, "nmrk", HOST, "ratc", 1)
end)
-- Off the beat of the ones above: a rule that counts from the shop gives the same times, one of the game's own beat others
at(8.7, function()
  opening("8.7 s, own good,", -1500, 1500, "ngme", PASS, "bspd")
  opening("8.7 s, added at once,", 0, 1500, "nmrk", HOST, "ratc", 0)
  opening("8.7 s, added 3 s later,", 1500, 1500, "nmrk", HOST, "ratc", 3)
end)
at(17, done)
