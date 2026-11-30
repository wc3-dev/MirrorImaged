-- What passives read: the values set on one ability, and the abilities made from another's code (decisions D930, D931). Damage-40: a footman with
-- Evasion (ACes, AEev's code, whose chance is 1) attacked by a footman and a rifleman, and hit from code. Damage-41: an attack's amount set to 0 in
-- DAMAGING or DAMAGED, from a footman with Envenomed Weapons (ACvs) and one with Bash (ACbh, AHbh's code, its chance set to 100): the buff it leaves
-- and the events. Damage-46: a footman's attack of 20 with Critical Strike (AOcr), its chance set to 100 and its multiplier to 2, and with AIxr.
--
-- The game's lines come from the facts check of 2026-11-28/29 (3.0.1.24371, classic graphics): this is its script damage-defenses, on the same map,
-- where these trials run together with the others of its damage checks, whose units can reach each other. So every trial is still made as it was
-- there, and only the lines of these three are given (out, below), so that the setup is the one measured.
local say = out
local function out(s)
  if s:find("^Damage%-4[016] ") and not s:find("^Damage%-46 ids") then say(string.sub(s, 1, 235)) end
end
local clock = CreateTimer()
TimerStart(clock, 1000, false, nil)
local function now() return TimerGetElapsed(clock) end
local function after(s, f) TimerStart(CreateTimer(), s, false, guard(f)) end
local function tf(v) return v and "t" or "f" end
local function f1(x) return string.format("%.2f", x) end
local Aatk = FourCC("Aatk")
local function gid(x) return GetHandleId(x) end
local function cc(id) return id > 0x20202020 and string.char((id >> 24) & 255, (id >> 16) & 255, (id >> 8) & 255, id & 255) or tostring(id) end

-- Every damaging and damaged event of players 0 and 1, kept per damaged unit: rec[unit] = { {k, amount, attackType, damageType, isAttack, weaponType, source, life, t}, ... };
-- hookIng[u] and hookEd[u] run inside the event after it is kept
local rec, hookIng, hookEd = {}, {}, {}
local function keep(kind)
  local t = BlzGetEventDamageTarget()
  local r = rec[t]
  if not r then r = {} rec[t] = r end
  local ev = { k = kind, amt = GetEventDamage(), at = gid(BlzGetEventAttackType()), dt = gid(BlzGetEventDamageType()), isA = BlzGetEventIsAttack(), wt = gid(BlzGetEventWeaponType()),
    src = GetEventDamageSource(), life = GetWidgetLife(t), t = now() }
  r[#r + 1] = ev
  local h = (kind == "ing" and hookIng or hookEd)[t]
  if h then h(ev, t) end
end
for p = 0, 1 do
  local a, b = CreateTrigger(), CreateTrigger()
  TriggerRegisterPlayerUnitEvent(a, Player(p), EVENT_PLAYER_UNIT_DAMAGING, nil)
  TriggerRegisterPlayerUnitEvent(b, Player(p), EVENT_PLAYER_UNIT_DAMAGED, nil)
  TriggerAddAction(a, guard(function() keep("ing") end))
  TriggerAddAction(b, guard(function() keep("ed") end))
end
local function clear(u) rec[u] = {} hookIng[u] = nil hookEd[u] = nil end
local function evs(u, from)
  local s = ""
  for i = from or 1, #(rec[u] or {}) do
    local e = rec[u][i]
    s = s .. string.format("%s%s %.2f(a%d d%d%s w%d)", i > (from or 1) and ", " or "", e.k, e.amt, e.at, e.dt, e.isA and " atk" or "", e.wt)
  end
  return s == "" and "no event" or s
end
local function count(u, kind) local n = 0 for _, e in ipairs(rec[u] or {}) do if e.k == kind then n = n + 1 end end return n end

-- units
local nextCell = 0
local function cell()
  nextCell = nextCell + 1
  local i = nextCell - 1
  return -1950 + 1300 * (i % 3), -1900 + 320 * (i // 3 % 12)
end
local function unit(p, id, x, y)
  local u = CreateUnit(Player(p), FourCC(id), x, y, 0)
  return u
end
local function inert(u) UnitRemoveAbility(u, Aatk) SetUnitPropWindow(u, 0) return u end
-- a footman target of armor 2 (the game's own), without its Attack, with life enough
local function tgt(x, y, p)
  local u = inert(unit(p or 1, "hfoo", x, y))
  BlzSetUnitMaxHP(u, 5000)
  SetWidgetLife(u, 5000)
  return u
end
local src = unit(0, "hfoo", 1900, 1900)
PauseUnit(src, true)
BlzSetUnitMaxHP(src, 50000)
SetWidgetLife(src, 50000)
local AT = {}
for i = 0, 6 do AT[i] = ConvertAttackType(i) end
local function DT(i) return ConvertDamageType(i) end
local function deal(t, amount, atk, atype, dtype, from)
  return UnitDamageTarget(from or src, t, amount, atk or false, false, atype or ATTACK_TYPE_NORMAL, dtype or DAMAGE_TYPE_NORMAL, WEAPON_TYPE_WHOKNOWS)
end
-- a hit's loss of life
local function hit(t, amount, atk, atype, dtype, from)
  local b = GetWidgetLife(t)
  local r = deal(t, amount, atk, atype, dtype, from)
  return r, b - GetWidgetLife(t)
end
-- Damage-20, 21, 29 to 41, 44 to 48, 51, 52: what shields, auras, immunities and abilities do to a hit, between its two events. Own probe.
-- Each trial: four hits from code at fresh footmen (or the type named) at a place where nothing fights, a hit at 50 life, and two real attacks of 20
-- (a footman's, a rifleman's) on a footman of its own; the line gives what damaging and damaged read and what the life lost.
local function safe(label, f)
  local ok, err = pcall(f)
  if not ok then out("error in " .. label .. ": " .. tostring(err)) end
end
local counter = 0
local function spot()
  counter = counter + 1
  return -900 + 120 * (counter % 15), 1000 + 70 * (counter // 15)
end
local SPECS = {
  { "normal", 100, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL },
  { "magic", 100, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_MAGIC },
  { "pierce", 100, false, ATTACK_TYPE_PIERCE, DAMAGE_TYPE_NORMAL },
  { "normal+atk", 100, true, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL },
}
local function name(id) local ok, n = pcall(GetObjectName, FourCC(id)) return ok and tostring(n) or "?" end
-- the three reads of the first hit a unit took, and what came back to a unit
local function reads(u, from)
  local r = rec[u] or {}
  local a, b = r[(from or 0) + 1], r[(from or 0) + 2]
  return string.format("ing %s ed %s", a and f1(a.amt) or "-", b and (b.k == "ed" and f1(b.amt) or "-") or "-")
end
-- mk(x, y) makes a fresh target
local function trial(n, label, mk, opts)
  opts = opts or {}
  local parts = {}
  for _, s in ipairs(SPECS) do
    local x, y = spot()
    local t = mk(x, y)
    clear(t)
    local life, mana = GetWidgetLife(t), GetUnitState(t, UNIT_STATE_MANA)
    local before = #(rec[src] or {})
    deal(t, s[2], s[3], s[4], s[5])
    local back = #(rec[src] or {}) - before
    local m2 = GetUnitState(t, UNIT_STATE_MANA)
    parts[#parts + 1] = string.format("%s %s lost %.2f%s%s", s[1], reads(t), life - GetWidgetLife(t), m2 ~= mana and string.format(" mana %.2f", mana - m2) or "",
      back > 0 and string.format(" back %d (%s)", back, evs(src, before + 1):sub(1, 60)) or "")
  end
  do
    local x, y = spot()
    local t = mk(x, y)
    SetWidgetLife(t, 50)
    clear(t)
    deal(t, 100, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL)
    parts[#parts + 1] = string.format("100 at life 50: alive %s life %.2f", tf(UnitAlive(t)), GetWidgetLife(t))
  end
  out(string.format("Damage-%s %s: %s", n, label, table.concat(parts, "; ", 1, 2)))
  out(string.format("Damage-%s %s (cont.): %s", n, label, table.concat(parts, "; ", 3, #parts)))
  if opts.noreal then return end
  local x, y = cell()
  local t = mk(x + 100, y)
  clear(t)
  local melee = unit(0, "hfoo", x + 100 - 70, y)
  local rifle = unit(0, "hrif", x + 100, y + 300)
  for _, a in ipairs({ melee, rifle }) do BlzSetUnitBaseDamage(a, 19, 0) BlzSetUnitDiceNumber(a, 1, 0) BlzSetUnitDiceSides(a, 1, 0) clear(a) end
  after(1, function() IssueTargetOrder(melee, "attack", t) end)
  after(3.2, function() PauseUnit(melee, true) IssueTargetOrder(rifle, "attack", t) end)
  after(5.5, function()
    PauseUnit(rifle, true)
    -- the first hit is the footman's, the first of the rifleman is the one after the footman's last: find them by source
    local mel, rif = "none", "none"
    local r = rec[t] or {}
    local mi, ri
    for i, e in ipairs(r) do
      if e.k == "ing" and e.src == melee and not mi then mi = i end
      if e.k == "ing" and e.src == rifle and not ri then ri = i end
    end
    if mi then mel = reads(t, mi - 1) end
    if ri then rif = reads(t, ri - 1) end
    out(string.format("Damage-%s %s real attacks of 20: footman's %s; rifleman's %s; things that came back to the attackers %d and %d", n, label, mel, rif, #(rec[melee] or {}), #(rec[rifle] or {})))
  end)
end
local function footman(x, y) return tgt(x, y) end
local function with(ability, setup)
  return function(x, y)
    local t = tgt(x, y)
    UnitAddAbility(t, FourCC(ability))
    if setup then setup(t) end
    return t
  end
end

after(0.5, function()
  SetPlayerTechResearched(Player(1), FourCC("Rhde"), 1)
  out(string.format("Damage-33 ids: ANms %s, Assk %s, Aegr %s, AUts %s, AHds %s, Aam2 %s, AIsr %s, ACes %s, Avul %s", name("ANms"), name("Assk"), name("Aegr"),
    name("AUts"), name("AHds"), name("Aam2"), name("AIsr"), name("ACes"), name("Avul")))
  out(string.format("Damage-46 ids: AOcr %s, AIxr %s, AIap %s, AIsc %s, AHas %s, ACah %s, Aspl %s, ACce %s", name("AOcr"), name("AIxr"), name("AIap"), name("AIsc"), name("AHas"), name("ACah"), name("Aspl"), name("ACce")))

  safe("plain", function() trial("36", "plain footman, for the others", footman) end)
  safe("invulnerable", function() trial("30", "Invulnerable (Avul)", with("Avul"), { noreal = false }) end)
  safe("mana shield", function()
    trial("33", "Mana Shield (ANms) on, 1000 mana", with("ANms", function(t) BlzSetUnitMaxMana(t, 1000) SetUnitState(t, UNIT_STATE_MANA, 1000) IssueImmediateOrder(t, "manashieldon") end))
    local x, y = spot()
    local t = with("ANms", function(t) BlzSetUnitMaxMana(t, 1000) SetUnitState(t, UNIT_STATE_MANA, 15) IssueImmediateOrder(t, "manashieldon") end)(x, y)
    clear(t)
    local l, m = GetWidgetLife(t), GetUnitState(t, UNIT_STATE_MANA)
    deal(t, 100, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL)
    out(string.format("Damage-33 Mana Shield with 15 mana and a hit of 100: %s lost %.2f mana left %.2f (was %.2f)", reads(t), l - GetWidgetLife(t), GetUnitState(t, UNIT_STATE_MANA), m))
  end)
  safe("hardened skin", function() trial("34", "Hardened Skin (Assk)", with("Assk")) end)
  safe("elune", function()
    trial("35", "Elune's Grace (Aegr) on a peasant", function(x, y)
      local t = inert(unit(1, "hpea", x, y))
      BlzSetUnitMaxHP(t, 5000) SetWidgetLife(t, 5000)
      UnitAddAbility(t, FourCC("Aegr"))
      return t
    end)
    trial("35", "a peasant without it", function(x, y) local t = inert(unit(1, "hpea", x, y)) BlzSetUnitMaxHP(t, 5000) SetWidgetLife(t, 5000) return t end, { noreal = true })
  end)
  safe("defend", function()
    trial("36", "footman, Defend researched, not defending", footman)
    trial("36", "footman defending", function(x, y) local t = tgt(x, y) IssueImmediateOrder(t, "defend") return t end)
  end)
  safe("carapace", function() trial("37", "Spiked Carapace (AUts)", with("AUts")) end)
  safe("divine shield", function()
    trial("38", "Divine Shield (AHds) on", with("AHds", function(t) BlzSetUnitMaxMana(t, 1000) SetUnitState(t, UNIT_STATE_MANA, 1000) IssueImmediateOrder(t, "divineshield") end))
  end)
  safe("ams", function()
    trial("39", "Anti-magic Shell (Aam2)", with("Aam2"))
    trial("39", "Spell Damage Reduction (AIsr)", with("AIsr"))
  end)
  safe("evasion", function()
    trial("40", "Evasion (ACes)", with("ACes", function(t)
      for _, f in ipairs({ "ABILITY_RLF_CHANCE_TO_EVADE", "ABILITY_RLF_CHANCE_TO_EVADE_EEV1" }) do
        if _G[f] then pcall(BlzSetAbilityRealLevelField, BlzGetUnitAbility(t, FourCC("ACes")), _G[f], 0, 1) end
      end
    end))
  end)

  -- Damage-29: a type changed in damaging decides spell immunity
  safe("29", function()
    local x, y = spot()
    local im = tgt(x, y)
    UnitAddAbility(im, FourCC("ACmi"))
    local function run(label, ing)
      clear(im)
      hookIng[im] = function() ing() end
      deal(im, 100, false, ATTACK_TYPE_NORMAL, label.dt or DAMAGE_TYPE_NORMAL)
    end
    local cases = {
      { "damage type magic set to normal", ATTACK_TYPE_NORMAL, DAMAGE_TYPE_MAGIC, function() BlzSetEventDamageType(DAMAGE_TYPE_NORMAL) end },
      { "attack type magic set to normal", ATTACK_TYPE_MAGIC, DAMAGE_TYPE_MAGIC, function() BlzSetEventAttackType(ATTACK_TYPE_NORMAL) end },
      { "damage type normal set to magic", ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL, function() BlzSetEventDamageType(DAMAGE_TYPE_MAGIC) end },
      { "attack type normal set to magic", ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL, function() BlzSetEventAttackType(ATTACK_TYPE_MAGIC) end },
    }
    for _, c in ipairs(cases) do
      clear(im)
      hookIng[im] = c[4]
      local b = GetWidgetLife(im)
      deal(im, 100, false, c[2], c[3])
      out(string.format("Damage-29 on a spell-immune footman, %s: damaging %d damaged %d lost %.2f", c[1], count(im, "ing"), count(im, "ed"), b - GetWidgetLife(im)))
    end
  end)

  -- Damage-31: an ethereal (banished) footman
  safe("31", function()
    local x, y = cell()
    local c = unit(0, "Hamg", x, y)
    inert(c)
    BlzSetUnitMaxMana(c, 1000) SetUnitState(c, UNIT_STATE_MANA, 1000)
    UnitAddAbility(c, FourCC("AHbn"))
    local t = tgt(x + 200, y)
    after(1, function() IssueTargetOrder(c, "banish", t) end)
    after(3, function()
      local parts = {}
      for _, s in ipairs({ { "normal", 100, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL }, { "normal+atk", 100, true, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL },
          { "universal", 100, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_UNIVERSAL }, { "magic", 100, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_MAGIC } }) do
        clear(t)
        local b = GetWidgetLife(t)
        local r = deal(t, s[2], s[3], s[4], s[5])
        parts[#parts + 1] = string.format("%s returned %s ing %d ed %d (%s) lost %.2f", s[1], tf(r), count(t, "ing"), count(t, "ed"), rec[t][2] and f1(rec[t][2].amt) or "-", b - GetWidgetLife(t))
      end
      out(string.format("Damage-31 ethereal %s: %s", tf(IsUnitType(t, UNIT_TYPE_ETHEREAL)), table.concat(parts, "; ")))
    end)
  end)

  -- Damage-20: Spirit Link
  safe("20", function()
    local x, y = cell()
    local c = unit(0, "Hamg", x, y)
    inert(c)
    BlzSetUnitMaxMana(c, 1000) SetUnitState(c, UNIT_STATE_MANA, 1000)
    out("Damage-20 spirit link added " .. tf(UnitAddAbility(c, FourCC("Aspl"))))
    local linked = {}
    for i = 1, 3 do
      local u = unit(0, "hfoo", x + 100 * i, y + 100)
      inert(u)
      BlzSetUnitMaxHP(u, 2000) SetWidgetLife(u, 2000)
      linked[i] = u
    end
    local tags = {}
    for i, u in ipairs(linked) do
      clear(u)
      hookIng[u] = function(ev) tags[#tags + 1] = string.format("%d ing %.1f a%d d%d%s", i, ev.amt, ev.at, ev.dt, ev.isA and " atk" or "") end
      hookEd[u] = function(ev) tags[#tags + 1] = string.format("%d ed %.1f", i, ev.amt) end
    end
    after(1, function() out("Damage-20 spirit link order " .. tf(IssueTargetOrder(c, "spiritlink", linked[1]))) end)
    after(4, function()
      for i, u in ipairs(linked) do BlzSetUnitArmor(u, 0) end
      for i = 1, 4 do end
      local tgt1 = linked[1]
      local before = {}
      for i, u in ipairs(linked) do before[i] = GetWidgetLife(u) end
      tags = {}
      deal(tgt1, 100, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL)
      local lost = ""
      for i, u in ipairs(linked) do lost = lost .. string.format(" %d:%.2f", i, before[i] - GetWidgetLife(u)) end
      out("Damage-20 100 at the first of three: lost" .. lost .. "; events " .. table.concat(tags, ", "):sub(1, 170))
    end)
  end)

  -- Damage-21: Thorns Aura
  safe("21", function()
    local x, y = cell()
    local t = tgt(x + 100, y)
    out("Damage-21 thorns added " .. tf(UnitAddAbility(t, FourCC("ACah"))))
    local a = unit(0, "hfoo", x, y)
    BlzSetUnitBaseDamage(a, 19, 0) BlzSetUnitDiceNumber(a, 1, 0) BlzSetUnitDiceSides(a, 1, 0)
    clear(t) clear(a)
    after(1, function() IssueTargetOrder(a, "attack", t) end)
    after(3, function()
      PauseUnit(a, true)
      out("Damage-21 target: " .. evs(t):sub(1, 150))
      out("Damage-21 attacker: " .. evs(a):sub(1, 150))
    end)
  end)

  -- Damage-41: an attack's amount set to 0 does not stop its poison or bash
  safe("41", function()
    for _, spec in ipairs({ { "ACvs", "Bpsd", "envenomed weapons" }, { "ACbh", "BPSE", "bash" } }) do
      for _, where in ipairs({ "ing", "ed" }) do
        local x, y = cell()
        local a = unit(0, "hfoo", x, y)
        out(string.format("Damage-41 %s added %s", spec[3], tf(UnitAddAbility(a, FourCC(spec[1])))))
        if spec[1] == "ACbh" then
          pcall(function() BlzSetAbilityRealLevelField(BlzGetUnitAbility(a, FourCC("ACbh")), ABILITY_RLF_CHANCE_TO_BASH, 0, 100) end)
          pcall(function() BlzSetAbilityRealLevelField(BlzGetUnitAbility(a, FourCC("ACbh")), ABILITY_RLF_CHANCE_TO_BASH, 0, 100) end)
        end
        local t = tgt(x + 70, y)
        clear(t)
        if where == "ing" then hookIng[t] = function() BlzSetEventDamage(0) end else hookEd[t] = function() BlzSetEventDamage(0) end end
        after(1, function() IssueTargetOrder(a, "attack", t) end)
        after(2.4, function()
          PauseUnit(a, true)
          out(string.format("Damage-41 %s, amount set to 0 in %s: buff %s level %d; events %s", spec[3], where, spec[2], GetUnitAbilityLevel(t, FourCC(spec[2])), evs(t):sub(1, 110)))
        end)
      end
    end
  end)

  -- Damage-44: universal from code takes its full amount
  safe("44", function()
    local x, y = spot()
    local p = inert(unit(1, "hmpr", x, y))
    local b = GetWidgetLife(p)
    deal(p, 12.5, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_UNIVERSAL)
    out(string.format("Damage-44 12.5 universal on a Priest: lost %.2f, read as damage type %d", b - GetWidgetLife(p), rec[p] and rec[p][2] and rec[p][2].dt or -1))
    local lostSum = 0
    for i = 1, 4 do
      after(0.5 * i, function()
        local l0 = GetWidgetLife(p)
        deal(p, 12.5, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_UNIVERSAL)
        lostSum = lostSum + (l0 - GetWidgetLife(p))
        if i == 4 then out(string.format("Damage-44 four ticks half a second apart: lost in total %.2f", lostSum)) end
      end)
    end
  end)

  -- Damage-46: crit
  safe("46", function()
    for _, spec in ipairs({ { "AOcr", "Blademaster critical strike 100% x2" }, { "AIxr", "item crit AIxr" } }) do
      local x, y = cell()
      local a = unit(0, "hfoo", x, y)
      BlzSetUnitBaseDamage(a, 19, 0) BlzSetUnitDiceNumber(a, 1, 0) BlzSetUnitDiceSides(a, 1, 0)
      out(string.format("Damage-46 %s added %s", spec[1], tf(UnitAddAbility(a, FourCC(spec[1])))))
      local ab = BlzGetUnitAbility(a, FourCC(spec[1]))
      pcall(function() BlzSetAbilityRealLevelField(ab, ABILITY_RLF_CHANCE_TO_CRITICAL_STRIKE, 0, 100) end)
      pcall(function() BlzSetAbilityRealLevelField(ab, ABILITY_RLF_DAMAGE_MULTIPLIER_OCR2, 0, 2) end)
      pcall(function() out(string.format("Damage-46 %s reads chance %.1f", spec[1], BlzGetAbilityRealLevelField(ab, ABILITY_RLF_CHANCE_TO_CRITICAL_STRIKE, 0))) end)
      local t = tgt(x + 70, y)
      BlzSetUnitArmor(t, 0)
      clear(t)
      after(1, function() IssueTargetOrder(a, "attack", t) end)
      after(3, function() PauseUnit(a, true) out(string.format("Damage-46 %s on armor 0: %s", spec[2], evs(t):sub(1, 150))) end)
    end
  end)

  -- Damage-47: ability amplification on the source
  safe("47", function()
    for _, id in ipairs({ "AIap", "AIsc" }) do
      local x, y = cell()
      local c = unit(0, "Hmkg", x, y)
      inert(c)
      SelectHeroSkill(c, FourCC("AHtb"))
      BlzSetUnitMaxMana(c, 1000) SetUnitState(c, UNIT_STATE_MANA, 1000)
      out(string.format("Damage-47 %s added %s", id, tf(UnitAddAbility(c, FourCC(id)))))
      local ab = BlzGetUnitAbility(c, FourCC(id))
      pcall(function() BlzSetAbilityRealLevelField(ab, ABILITY_RLF_DAMAGE_AMPLIFICATION, 0, 0.5) end)
      pcall(function() out(string.format("Damage-47 %s amplification reads %.2f", id, BlzGetAbilityRealLevelField(ab, ABILITY_RLF_DAMAGE_AMPLIFICATION, 0))) end)
      local parts = {}
      for _, s in ipairs({ { "magic from code 100", 100, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_MAGIC }, { "normal 100", 100, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL }, { "attack type magic 200", 200, ATTACK_TYPE_MAGIC, DAMAGE_TYPE_NORMAL } }) do
        local t = tgt(x + 100, y + 60)
        BlzSetUnitArmor(t, 0)
        clear(t)
        deal(t, s[2], false, s[3], s[4], c)
        parts[#parts + 1] = string.format("%s: %s", s[1], reads(t))
      end
      local t2 = tgt(x + 300, y)
      clear(t2)
      after(1, function() IssueTargetOrder(c, "thunderbolt", t2) end)
      after(3, function() out(string.format("Damage-47 %s: %s; Storm Bolt: %s", id, table.concat(parts, "; "), evs(t2):sub(1, 120))) end)
    end
  end)

  -- Damage-48: magic resistance of a holder of Sacred Aura-like abilities
  safe("48", function()
    local x, y = cell()
    local h = unit(1, "hfoo", x, y)
    out("Damage-48 AHas added " .. tf(UnitAddAbility(h, FourCC("AHas"))))
    pcall(function() BlzSetAbilityRealLevelField(BlzGetUnitAbility(h, FourCC("AHas")), ABILITY_RLF_SPELL_DAMAGE_RESISTANCE, 0, 0.5) end)
    for _, s in ipairs({ { "magic from code 100", 100, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_MAGIC }, { "attack type magic 200", 200, ATTACK_TYPE_MAGIC, DAMAGE_TYPE_NORMAL }, { "normal 100", 100, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL } }) do
      local t = tgt(x + 200, y + 100)
      UnitAddAbility(t, FourCC("AHas"))
      clear(t)
      deal(t, s[2], false, s[3], s[4])
      out(string.format("Damage-48 holder of AHas, %s: %s", s[1], reads(t)))
    end
  end)

  -- Damage-51: armor cuts only damage type normal; the attack type's row cuts every damage type
  safe("51", function()
    local lines = {}
    for d = 0, 26 do
      local parts = {}
      for _, armor in ipairs({ 0, 10 }) do
        local t = tgt(-1900, 1500)
        BlzSetUnitArmor(t, armor)
        local b = GetWidgetLife(t)
        deal(t, 100, false, ATTACK_TYPE_NORMAL, DT(d))
        parts[#parts + 1] = string.format("%.2f", b - GetWidgetLife(t))
        RemoveUnit(t)
      end
      lines[#lines + 1] = string.format("%d:%s", d, table.concat(parts, "/"))
    end
    for i = 1, #lines, 7 do out("Damage-51 100 by damage type at armor 0/10: " .. table.concat(lines, " ", i, math.min(i + 6, #lines))) end
    local parts = {}
    for a = 0, 6 do
      local t = tgt(-1900, 1500)
      BlzSetUnitArmor(t, 10)
      local b = GetWidgetLife(t)
      deal(t, 100, false, AT[a], DAMAGE_TYPE_NORMAL)
      parts[#parts + 1] = string.format("%d:%.2f", a, b - GetWidgetLife(t))
      RemoveUnit(t)
    end
    out("Damage-51 100 normal at armor 10 by attack type: " .. table.concat(parts, " "))
  end)

  -- Damage-52: negative armor
  safe("52", function()
    local parts = {}
    for _, armor in ipairs({ -1, -2, -2.5, -3, -5, -10, -19, -20, -30, -50, -100 }) do
      local t = tgt(-1900, 1500)
      BlzSetUnitArmor(t, armor)
      local b = GetWidgetLife(t)
      deal(t, 100, false, ATTACK_TYPE_NORMAL, DAMAGE_TYPE_NORMAL)
      out(string.format("Damage-52 100 normal at armor %g: lost %.2f (reads back %g)", armor, b - GetWidgetLife(t), BlzGetUnitArmor(t)))
      RemoveUnit(t)
    end

  end)
end)
after(10, function() done() end)
