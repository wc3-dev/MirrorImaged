-- A carried item removed, a footman's inventory before and after Backpack, and a hero carrying two items removed.
-- The calls are those of parts of three of the facts check's probes of 11-28, which the game's lines come from. Here they run one after
-- another, and the first hero stands elsewhere; no line reads its place or the time before its part.
local P0 = Player(0)
local function tf(v) return v and "t" or "f" end
local function s(v) return v and "1" or "0" end
local function UnitInventoryCount(u) -- blizzard.j's, not a native
  local n = 0
  for i = 0, UnitInventorySize(u) - 1 do if UnitItemInSlot(u, i) then n = n + 1 end end
  return n
end

local h = CreateUnit(P0, FourCC("Hpal"), -1200, -1400, 0)
local it = CreateItem(FourCC("phea"), 0, 0)
UnitAddItem(h, it)
local n = 0
local t = CreateTrigger()
TriggerRegisterPlayerUnitEvent(t, P0, EVENT_PLAYER_UNIT_DROP_ITEM, nil)
TriggerAddAction(t, guard(function() n = n + 1 out("drop event inside call " .. tf(GetManipulatedItem() == it)) end))
RemoveItem(it)
out("after RemoveItem events " .. n .. " count " .. UnitInventoryCount(h) .. " has " .. tf(UnitHasItem(h, it)))
TimerStart(CreateTimer(), 0.5, false, guard(function()
  out("0.5 s later events " .. n)
  DestroyTrigger(t)

  local u = CreateUnit(P0, FourCC("hfoo"), -600, -800, 0)
  UnitAddAbility(u, FourCC("Aihn"))
  local potion = CreateItem(FourCC("phea"), -600, -800)
  out("Aihn inventory size " .. UnitInventorySize(u) .. " add " .. tostring(UnitAddItem(u, potion)))
  SetPlayerTechResearched(P0, FourCC("Rhpm"), 1)
  out("after Rhpm size " .. UnitInventorySize(u) .. " add " .. tostring(UnitAddItem(u, potion)))

  local clock = CreateTimer()
  TimerStart(clock, 1000.0, false, nil)
  local seq, t0 = 0, 0
  -- The hero's enter event is the first
  local world = CreateRegion()
  RegionAddRect(world, GetWorldBounds())
  local enter = CreateTrigger()
  TriggerRegisterEnterRegion(enter, world, nil)
  TriggerAddAction(enter, function() seq = seq + 1 end)
  local drops = CreateTrigger()
  TriggerRegisterPlayerUnitEvent(drops, P0, EVENT_PLAYER_UNIT_DROP_ITEM, nil)
  TriggerAddAction(drops, function()
    local m = GetManipulatingUnit()
    seq = seq + 1
    out(string.format("drop #%d manipulating type %s item %s t %.3f", seq, GetUnitTypeId(m) ~= 0 and "valid" or "0",
      GetItemTypeId(GetManipulatedItem()) ~= 0 and "valid" or "0", TimerGetElapsed(clock) - t0))
  end)
  TimerStart(CreateTimer(), 0.5, false, guard(function()
    local hero = CreateUnit(P0, FourCC("Hpal"), 1000, -1500, 0)
    UnitAddItem(hero, CreateItem(FourCC("ratc"), 1000, -1500))
    UnitAddItem(hero, CreateItem(FourCC("rde1"), 1000, -1500))
    out("carrying item0 " .. s(UnitItemInSlot(hero, 0) ~= nil) .. " item1 " .. s(UnitItemInSlot(hero, 1) ~= nil))
    seq = 0
    t0 = TimerGetElapsed(clock)
    RemoveUnit(hero)
    out("RemoveUnit returned; hero type " .. (GetUnitTypeId(hero) ~= 0 and "valid" or "0") .. " events so far " .. seq)
    TimerStart(CreateTimer(), 0.5, false, guard(function()
      out("0.5 s later hero type " .. GetUnitTypeId(hero))
      done()
    end))
  end))
end))
