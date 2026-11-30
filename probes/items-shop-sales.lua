-- Buying from neutral shops (standard data): whose the sell event is, its order and what it reads, for an item and a unit; a buyer with six full
-- slots, alone and with another hero farther off; a footman, before and after Backpack; and how far off the buyer can be.
-- A good is added 4 s after its shop was made and bought 0.5 s or more later, when it is on sale by every measurement so far. The units of
-- one part are gone before the next. An event's action reads the sold item's type and whether it is owned, nothing else of it. About 64 s, as a
-- camp's unit is on sale from 60 s into the game.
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

-- The events of a buy
local log, before = {}, 0
local shops = {}
local function watch()
  for name, p in pairs({ buyer = P0, passive = PASS, hostile = HOST }) do
    for kind, e in pairs({ item = EVENT_PLAYER_UNIT_SELL_ITEM, unit = EVENT_PLAYER_UNIT_SELL }) do
      local t = CreateTrigger()
      TriggerRegisterPlayerUnitEvent(t, p, e, nil)
      TriggerAddAction(t, guard(function()
        local sold = kind == "item" and GetSoldItem() or nil
        log[#log + 1] = string.format("sell %s for %s: shop %s selling %s buying %s type %s owned %s manipulated %s unit %s player %d paid %d", kind, name,
          tf(GetTriggerUnit() == shops.shop), tf(GetSellingUnit() == shops.shop), tf(GetBuyingUnit() == shops.hero), iid(sold), sold and tf(IsItemOwned(sold)) or "-",
          tf(GetManipulatedItem() ~= nil), tf(GetSoldUnit() ~= nil), GetPlayerId(GetTriggerPlayer()), before - gold())
      end))
    end
  end
  local p = CreateTrigger()
  TriggerRegisterPlayerUnitEvent(p, P0, EVENT_PLAYER_UNIT_PICKUP_ITEM, nil)
  TriggerAddAction(p, guard(function() log[#log + 1] = "pick " .. iid(GetManipulatedItem()) .. " paid " .. (before - gold()) end))
end
local function bought(label, shop, hero, good)
  shops.shop, shops.hero, log, before = shop, hero, {}, gold()
  local answer = buy(shop, good)
  out(label .. ": " .. tf(answer) .. " events " .. #log .. " paid " .. (before - gold()))
  -- pairs gives the registrations no order of its own: the lines of one kind are for one player only
  for _, line in ipairs(log) do out("  " .. line) end
end
local function ground(x, y)
  local n = 0
  EnumItemsInRect(Rect(x - 400, y - 400, x + 400, y + 400), nil, function() n = n + 1 end)
  return n
end

at(0, function()
  watch()
  make("nmrk", PASS, -1500, 0)
  make("Hpal", P0, -1400, 0)
  make("nmrk", HOST, 0, 0)
  make("Hpal", P0, 100, 0)
  local pass, passHero, host, hostHero = made[1], made[2], made[3], made[4]
  at(4, function()
    AddItemToStock(pass, id("ratc"), 2, 2)
    AddItemToStock(host, id("ratc"), 2, 2)
    at(0.5, function()
      bought("passive shop", pass, passHero, "ratc")
      bought("hostile shop", host, hostHero, "ratc")
      bought("not sold there", host, hostHero, "rde1")
    end)
  end)
end)
at(6, clear)

-- Room: a hero with six full slots, then also an empty one farther off
at(7, function()
  local shop = make("nmrk", HOST, 0, 0)
  local full = make("Hpal", P0, 100, 0)
  for _ = 1, 6 do UnitAddItemById(full, id("rde1")) end
  at(4, function()
    AddItemToStock(shop, id("ratc"), 9, 9)
    at(0.5, function()
      bought("six full slots", shop, full, "ratc")
      out("six full slots: items " .. count(full) .. " on the ground " .. ground(0, 0))
      local other = make("Hpal", P0, 0, 250)
      at(0.5, function()
        bought("six full slots and another hero farther off", shop, other, "ratc")
        out("and another hero farther off: items " .. count(full) .. " and " .. count(other) .. " on the ground " .. ground(0, 0))
      end)
    end)
  end)
end)
at(13, clear)

-- A footman alone, before and after Backpack
at(14, function()
  local shop = make("nmrk", HOST, 0, 0)
  local f = make("hfoo", P0, 100, 0)
  at(4, function()
    AddItemToStock(shop, id("ratc"), 9, 9)
    at(0.5, function()
      bought("footman", shop, f, "ratc")
      out("footman: size " .. UnitInventorySize(f) .. " items " .. count(f) .. " on the ground " .. ground(0, 0))
      SetPlayerTechResearched(P0, id("Rhpm"), 1)
      bought("footman with Backpack", shop, f, "ratc")
      out("footman with Backpack: size " .. UnitInventorySize(f) .. " items " .. count(f) .. " on the ground " .. ground(0, 0))
    end)
  end)
end)
at(20, clear)

-- How far off: the hero comes nearer, along x
at(21, function()
  local shop = make("nmrk", HOST, 0, -1000)
  local hero = make("Hpal", P0, 1200, -1000)
  at(4, function()
    AddItemToStock(shop, id("ratc"), 99, 99)
    local places = { 1000, 900, 800, 700, 650, 600, 550, 500, 450, 400, 350, 300 }
    local answers = {}
    local k = 0
    local t = CreateTimer()
    TimerStart(t, 0.5, true, guard(function()
      if k > 0 then
        answers[k] = places[k] .. " " .. tf(buy(shop, "ratc"))
        empty(hero)
      end
      k = k + 1
      if places[k] then
        SetUnitPosition(hero, places[k], -1000)
      else
        PauseTimer(t)
        out("bought from: " .. table.concat(answers, ", "))
      end
    end))
  end)
end)
at(33, clear)

-- A mercenary camp's unit, on sale from 60 s into the game, and again at once
at(47, function()
  local camp = make("nmer", PASS, 0, 0)
  local hero = make("Hpal", P0, 200, 0)
  at(15, function()
    bought("camp", camp, hero, "nfsp")
    bought("camp again", camp, hero, "nfsp")
  end)
end)
at(64, done)
