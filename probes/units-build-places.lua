-- Where IssueBuildOrderById takes a building: each order stopped at once, from a builder 2,000 or more away, an obstacle made, asked about
-- and removed on three steps 0.1 s apart. On the map with a computer (playable -512..512 x -256..256, no pathing file). The labels
-- number the facts of game-facts.md's "Where a building can be placed (11-28)", which other probes measured on another map.
-- The same script ran in the game for the facts check (11-28); only its step for Pathing-27 (the playable area), which made nothing, is out.
-- Each answer is x,y:answer/rule: the game's answer, then the script's own rectangle rule, to read the answers against (the rule isn't the
-- game's: it knows no Necropolis, Ziggurat, blight, ground or mine distance, and keeps buildings in the playable area, which the game
-- didn't here). The script never read where an obstacle stood.
local p, p1 = Player(0), Player(1)
local fmt = string.format
local function tf(v) return v and "t" or "f" end
SetPlayerState(p, PLAYER_STATE_RESOURCE_GOLD, 100000)
SetPlayerState(p, PLAYER_STATE_RESOURCE_LUMBER, 100000)
SetPlayerState(p1, PLAYER_STATE_RESOURCE_GOLD, 100000)
SetPlayerState(p1, PLAYER_STATE_RESOURCE_LUMBER, 100000)
local NP = select(2, pcall(Player, PLAYER_NEUTRAL_PASSIVE))
local NA = select(2, pcall(Player, PLAYER_NEUTRAL_AGGRESSIVE))
local function mk(pl, id, x, y) return CreateUnit(pl, FourCC(id), x, y, 0) end
local peas = mk(p, "hpea", -2000, -2000)
local peon = mk(p, "opeo", -2000, -1900)
local aco = mk(p, "uaco", -2000, -1800)
local wisp = mk(p, "ewsp", -2000, -1700)
local hall0 = mk(p, "htow", 1700, 1700)   -- the Barracks needs a Town Hall; far from every test
local STOP = 851972
local function ask(b, id, x, y)
  local r = IssueBuildOrderById(b, FourCC(id), x, y)
  IssueImmediateOrderById(b, STOP)
  return r
end
local H = {hhou = 64, otrb = 96, hbar = 192, htow = 256, ogre = 256}
local ODD = {otrb = true}
local function snap(v, odd) local a = math.floor(math.abs(v) / 64) * 64; if odd then a = a + 32 end; return v < 0 and -a or a end
local function rule(id, x, y, obs)
  local h = H[id]
  if not h then return nil end
  local px, py = snap(x, ODD[id]), snap(y, ODD[id])
  if px - h < -512 or px + h > 512 or py - h < -256 or py + h > 256 then return false end
  for _, o in ipairs(obs or {}) do
    if math.abs(px - o[1]) < h + o[3] and math.abs(py - o[2]) < h + o[3] then return false end
  end
  return true
end
local function emit(label, items)
  local line = label
  for _, it in ipairs(items) do
    if #line + #it + 1 > 235 then out(line) line = label end
    line = line .. " " .. it
  end
  out(line)
end
local function row(label, b, id, pts, obs)
  local s = {}
  for _, q in ipairs(pts) do
    s[#s + 1] = fmt("%d,%d:%s/%s", q[1], q[2], tf(ask(b, id, q[1], q[2])), tf(rule(id, q[1], q[2], obs)))
  end
  emit(label .. " " .. id, s)
end
local function xs(list, y) local r = {} for _, x in ipairs(list) do r[#r + 1] = {x, y or 0} end return r end
local function ys(x, list) local r = {} for _, y in ipairs(list) do r[#r + 1] = {x, y} end return r end

-- The steps run one per 0.1 s after the construction jobs (13 s)
local Q = {}
local function step(f) Q[#Q + 1] = f end
local function with(create, query)
  local h
  step(function() h = create() end)
  step(function() query() end)
  step(function() if h then h() end end)
end
local function unitObs(pl, id, x, y) return function() local u = mk(pl, id, x, y); return function() RemoveUnit(u) end end end
local function treeObs(x, y) return function() local d = CreateDestructable(FourCC("LTlt"), x, y, 0, 1, 0); return function() RemoveDestructable(d) end end end

-- Pathing-21: constructions from orders at odd places; where each building stood (at the construct start). One more: an own footman at a
-- Farm's middle, how far it stood 0.5 s and 2 s after the start (Pathing-25).
local jobs = {
  {"hhou", 431, 167}, {"hhou", -465, -199}, {"hhou", -233, 100},
  {"otrb", 431, -99}, {"otrb", -401, -100}, {"hbar", 100, -50}, {"hhou", -384, 128, "push"},
}
for _, j in ipairs(jobs) do
  j.b = mk(p, j[1] == "otrb" and "opeo" or "hpea", j[2] - 300, j[3] + 800)
end
local foot = mk(p, "hfoo", -384, 128)
local tr = CreateTrigger()
TriggerRegisterPlayerUnitEvent(tr, p, EVENT_PLAYER_UNIT_CONSTRUCT_START, nil)
TriggerAddAction(tr, guard(function()
  local s = GetConstructingStructure()
  local id = GetUnitTypeId(s)
  local best, bd
  for _, j in ipairs(jobs) do
    if FourCC(j[1]) == id and not j.sx then
      local d = (GetUnitX(s) - j[2]) ^ 2 + (GetUnitY(s) - j[3]) ^ 2
      if not bd or d < bd then best, bd = j, d end
    end
  end
  if not best then return end
  best.sx, best.sy = GetUnitX(s), GetUnitY(s)
  if best[4] == "push" then
    local function d() return SquareRoot((GetUnitX(foot) - best.sx) ^ 2 + (GetUnitY(foot) - best.sy) ^ 2) end
    TimerStart(CreateTimer(), 0.5, false, guard(function() out(fmt("Pathing-25 own footman at the Farm's middle: %.0f away 0.5 s after the start", d())) end))
    TimerStart(CreateTimer(), 2, false, guard(function() out(fmt("Pathing-25 own footman at the Farm's middle: %.0f away 2 s after the start", d())) RemoveUnit(s) end))
  else
    RemoveUnit(s)
  end
end))
for _, j in ipairs(jobs) do
  j.ans = IssueBuildOrderById(j.b, FourCC(j[1]), j[2], j[3])
end
TimerStart(CreateTimer(), 10, false, guard(function()
  for _, j in ipairs(jobs) do
    if j[4] ~= "push" then
      out(fmt("Pathing-21 %s ask %d,%d answer %s stood %s rule %d,%d", j[1], j[2], j[3], tf(j.ans), j.sx and fmt("%.0f,%.0f", j.sx, j.sy) or "none", snap(j[2], ODD[j[1]]), snap(j[3], ODD[j[1]])))
    else
      out(fmt("Pathing-21 push job ans %s stood %s", tf(j.ans), j.sx and fmt("%.0f,%.0f", j.sx, j.sy) or "none"))
    end
  end
end))

-- Pathing-20: the answers
step(function()
  local nearHidden, nearPaused = mk(p, "hpea", -2000, -1500), mk(p, "hpea", -2000, -1400)
  ShowUnit(nearHidden, false)
  PauseUnit(nearPaused, true)
  local far = mk(p, "hpea", -1500, -1500)
  out(fmt("Pathing-20 free place %s; 3000 away (%.0f) %s; hidden builder %s; paused builder %s", tf(ask(peas, "hhou", 0, 0)),
    SquareRoot(2448 ^ 2 + 2192 ^ 2), tf(ask(peas, "hhou", 448, 192)), tf(ask(nearHidden, "hhou", 0, 0)), tf(ask(nearPaused, "hhou", 0, 0))))
  out(fmt("Pathing-20 off the map x 5000 %s; x -5000 %s; type the builder cannot build (otrb for a peasant) %s; outside the playable area inside the world bounds (x 1500) %s",
    tf(ask(peas, "hhou", 5000, 0)), tf(ask(peas, "hhou", -5000, 0)), tf(ask(peas, "otrb", 0, 0)), tf(ask(peas, "hhou", 1500, 0))))
  SetPlayerState(p, PLAYER_STATE_RESOURCE_GOLD, 0)
  SetPlayerState(p, PLAYER_STATE_RESOURCE_LUMBER, 0)
  out(fmt("Pathing-20 at 0 gold and 0 lumber %s", tf(ask(peas, "hhou", 0, 0))))
  SetPlayerState(p, PLAYER_STATE_RESOURCE_GOLD, 100000)
  SetPlayerState(p, PLAYER_STATE_RESOURCE_LUMBER, 100000)
  -- 200 orders, each stopped
  local n, c0 = 0, os.clock()
  for i = 1, 200 do
    if ask(peas, "hhou", -448 + (i % 15) * 64, -192 + (i % 7) * 64) then n = n + 1 end
  end
  local c1 = os.clock()
  out(fmt("Pathing-20 200 orders: %d true, os.clock %s", n, c1 and c0 and fmt("%.3f", c1 - c0) or "?"))
  -- the current order of a builder on its way
  local r = IssueBuildOrderById(far, FourCC("hhou"), 0, 0)
  local o = GetUnitCurrentOrder(far)
  out(fmt("Pathing-20 builder just ordered: ans %s order %d is the Farm's type %s string '%s'", tf(r), o, tf(o == FourCC("hhou")), tostring(OrderId2String(o))))
  TimerStart(CreateTimer(), 1, false, guard(function()
    local o2 = GetUnitCurrentOrder(far)
    out(fmt("Pathing-20 builder 1 s later: order %d is the Farm's type %s string '%s' distance %.0f", o2, tf(o2 == FourCC("hhou")), tostring(OrderId2String(o2)),
      SquareRoot(GetUnitX(far) ^ 2 + GetUnitY(far) ^ 2)))
    IssueImmediateOrderById(far, STOP)
  end))
  local up = IssueImmediateOrderById(hall0, FourCC("hkee"))
  out(fmt("Pathing-20 Town Hall ordered to upgrade (hkee): ans %s order %d", tf(up), GetUnitCurrentOrder(hall0)))
end)
-- a refused place, for the answer's false
with(unitObs(p, "hhou", 0, 0), function()
  out(fmt("Pathing-20 on a finished Farm at 0,0 %s; beside it at 192,0 %s", tf(ask(peas, "hhou", 0, 0)), tf(ask(peas, "hhou", 192, 0))))
end)

-- Pathing-22: the cells
local XS = {0, 32, 63, 64, 95, 96, 111, 112, 127, 128, 129, 160, 192, 255, 256, 300, 304, 319, 320, 383, 384, 448}
local YS = {0, 32, 64, 95, 96, 111, 112, 127, 128, 129, 192}
local FARM = {{0, 0, 64}}
with(unitObs(p, "hhou", 0, 0), function()
  row("Pathing-22 own Farm at 0,0, x:", peas, "hhou", xs(XS, 0), FARM)
  row("Pathing-22 own Farm at 0,0, y:", peas, "hhou", ys(0, YS), FARM)
  row("Pathing-22 own Farm at 0,0, x:", peon, "otrb", xs({0, 32, 64, 96, 128, 160, 192, 224, 256}, 64), FARM)
  row("Pathing-22 own Farm at 0,0, x:", peas, "hbar", xs({0, 64, 128, 192, 256, 320}, 0), FARM)
end)
with(unitObs(p1, "hhou", 0, 0), function() row("Pathing-22 other player's Farm at 0,0, x:", peas, "hhou", xs({0, 63, 64, 111, 112, 127, 128, 192}, 0), FARM) end)
with(treeObs(0, 0), function() row("Pathing-22 tree LTlt at 0,0, x:", peas, "hhou", xs({0, 63, 64, 111, 112, 127, 128, 192}, 0), FARM) end)
with(unitObs(p, "htow", 0, 0), function() row("Pathing-22 own Town Hall at 0,0, x:", peas, "hhou", xs({128, 192, 240, 255, 256, 300, 304, 319, 320, 384}, 0), {{0, 0, 256}}) end)
with(unitObs(NP, "ngol", 0, 0), function() row("Pathing-22 gold mine at 0,0, x:", peas, "hhou", xs({128, 192, 240, 255, 256, 300, 304, 319, 320, 384}, 0), {{0, 0, 256}}) end)
with(unitObs(p, "htow", -256, 0), function() row("Pathing-22 own Town Hall at -256,0, x:", peas, "htow", xs({-256, -192, -64, 0, 64, 128, 192, 240, 255, 256}, 0), {{-256, 0, 256}}) end)
with(unitObs(p1, "htow", -256, 0), function() row("Pathing-22 other player's Town Hall at -256,0, x:", peas, "htow", xs({-64, 0, 128, 192, 255, 256}, 0), {{-256, 0, 256}}) end)

-- Pathing-23: IsTerrainPathable around a Farm, a Town Hall, a tree and a gold mine (true is the game's "not pathable")
local PTS = {{0, 0}, {40, 0}, {-40, 0}, {0, 40}, {80, 0}, {100, 0}, {140, 0}, {200, 0}, {250, 0}, {300, 0}}
local function pathrow(label)
  local s = {}
  for _, q in ipairs(PTS) do
    s[#s + 1] = fmt("%d,%d:%s%s%s", q[1], q[2], tf(IsTerrainPathable(q[1], q[2], PATHING_TYPE_WALKABILITY)), tf(IsTerrainPathable(q[1], q[2], PATHING_TYPE_FLYABILITY)), tf(IsTerrainPathable(q[1], q[2], PATHING_TYPE_BUILDABILITY)))
  end
  emit(label .. " (walk fly build, t = not pathable)", s)
end
step(function() pathrow("Pathing-23 empty ground") end)
with(unitObs(p, "hhou", 0, 0), function() pathrow("Pathing-23 Farm") end)
with(unitObs(p, "htow", 0, 0), function() pathrow("Pathing-23 Town Hall") end)
with(treeObs(0, 0), function() pathrow("Pathing-23 tree") end)
with(unitObs(NP, "ngol", 0, 0), function() pathrow("Pathing-23 gold mine") end)

-- Pathing-24: SetTerrainPathable
local function setrow(label, kind)
  local s = {}
  for _, q in ipairs({{-16, 0}, {16, 0}, {0, -16}, {0, 16}, {0, 0}}) do s[#s + 1] = fmt("%d,%d:%s", q[1], q[2], tf(IsTerrainPathable(q[1], q[2], kind))) end
  emit(label .. " cells read", s)
  row(label .. " hall x:", peas, "htow", xs({-256, -192, -128, -64, 0, 64, 128, 192, 256}, 0), {})
  row(label .. " farm x:", peas, "hhou", xs({-192, -128, -96, -64, 0, 64, 96, 128, 192}, 0), {})
  row(label .. " burrow x:", peon, "otrb", xs({-192, -128, -64, 0, 64, 128}, 64), {})
  row(label .. " barracks x:", peas, "hbar", xs({-256, -192, -128, -64, 0, 64, 128, 192}, 0), {})
end
for _, k in ipairs({{"BUILDABILITY", PATHING_TYPE_BUILDABILITY}, {"WALKABILITY", PATHING_TYPE_WALKABILITY}, {"FLYABILITY", PATHING_TYPE_FLYABILITY}}) do
  step(function() SetTerrainPathable(0, 0, k[2], false) end)
  step(function() setrow("Pathing-24 cell at 0,0 set not " .. k[1], k[2]) end)
  step(function() SetTerrainPathable(0, 0, k[2], true) end)
end
-- a cell set not buildable beside where a Farm at 128,0 would have its cells (64..192 in x)
step(function() SetTerrainPathable(200, 0, PATHING_TYPE_BUILDABILITY, false) end)
step(function() row("Pathing-24 cell at 200,0 set not buildable, farm x:", peas, "hhou", xs({0, 64, 96, 128, 160, 192, 256}, 0), {}) end)
step(function() SetTerrainPathable(200, 0, PATHING_TYPE_BUILDABILITY, true) end)

-- Pathing-25: units in the way, at a Farm at 0,0 (cells -64..64)
local function case(label, pl, id, x, y, mod)
  local u
  step(function() u = mk(pl, id, x, y); if mod then mod(u) end end)
  step(function()
    out(fmt("Pathing-25 %s: unit at %.0f,%.0f col %s ans %s", label, GetUnitX(u), GetUnitY(u), tostring(BlzGetUnitCollisionSize and BlzGetUnitCollisionSize(u)), tf(ask(peas, "hhou", 0, 0))))
  end)
  step(function() RemoveUnit(u) end)
end
step(function() SetPlayerAlliance(p, p1, ALLIANCE_PASSIVE, false) SetPlayerAlliance(p1, p, ALLIANCE_PASSIVE, false) out(fmt("Pathing-25 enemy %s", tf(IsPlayerEnemy(p, p1)))) end)
case("own footman at the middle", p, "hfoo", 0, 0)
case("own footman at the middle, paused", p, "hfoo", 0, 0, function(u) PauseUnit(u, true) end)
case("enemy footman at the middle", p1, "hfoo", 0, 0)
case("enemy footman at the middle, paused", p1, "hfoo", 0, 0, function(u) PauseUnit(u, true) end)
case("enemy footman, hidden", p1, "hfoo", 0, 0, function(u) ShowUnit(u, false) end)
case("enemy gryphon rider (flier)", p1, "hgry", 0, 0)
case("neutral passive footman", NP, "hfoo", 0, 0)
case("neutral aggressive footman", NA, "hfoo", 0, 0)
step(function() SetPlayerAlliance(p, p1, ALLIANCE_PASSIVE, true) SetPlayerAlliance(p1, p, ALLIANCE_PASSIVE, true) end)
case("allied passive both ways footman", p1, "hfoo", 0, 0)
step(function() SetPlayerAlliance(p, p1, ALLIANCE_PASSIVE, false) SetPlayerAlliance(p1, p, ALLIANCE_PASSIVE, false) end)
-- the builder itself at the middle
step(function() SetUnitPosition(peas, 0, 0) end)
step(function() out(fmt("Pathing-25 the builder itself at the middle: ans %s", tf(ask(peas, "hhou", 0, 0)))) end)
step(function() SetUnitPosition(peas, -2000, -2000) end)
-- sizes: the collision sizes of some types, then each distinct size by an enemy at the cell edge (x 64) plus its size plus d
local cands = {"hfoo", "hrif", "hkni", "hmtm", "ogru", "otau", "nmgd", "umtw", "ugho", "nogr", "ntrt", "nfro", "hmtt", "nwlg", "nssp"}
local sizes, seen = {}, {}
for _, c in ipairs(cands) do
  local u = mk(p1, c, 1900, 1900)
  if u then
    local s = BlzGetUnitCollisionSize(u)
    local key = fmt("%.0f", s)
    if not seen[key] and not IsUnitType(u, UNIT_TYPE_FLYING) then seen[key] = c; sizes[#sizes + 1] = {c, s} end
    RemoveUnit(u)
  end
end
local list = {}
for _, s in ipairs(sizes) do list[#list + 1] = s[1] .. "=" .. fmt("%.0f", s[2]) end
step(function() emit("Pathing-25 enemy types by collision size:", list) end)
for _, s in ipairs(sizes) do
  for _, d in ipairs({-4, -1, 0, 1, 8}) do
    local u
    step(function() u = mk(p1, s[1], 64 + s[2] + d, 0) end)
    step(function() out(fmt("Pathing-25 enemy %s size %.0f at x %.0f (cell edge 64 + size + %d): ans %s", s[1], s[2], GetUnitX(u), d, tf(ask(peas, "hhou", 0, 0)))) end)
    step(function() RemoveUnit(u) end)
  end
end

-- Pathing-26: blight
local zig = {}
for x = -320, 320, 32 do zig[#zig + 1] = {x, 0} end
step(function() SetBlight(p, 0, 0, 192, true) end)
step(function()
  local s = ""
  for x = -416, 416, 32 do s = s .. (IsPointBlighted(x + 16, 16) and "b" or ".") end
  out("Pathing-26 SetBlight radius 192 at 0,0, IsPointBlighted at the cell middles x -400 to 432 step 32, y 16: " .. s)
  local lo, hi
  for x = -512, 512, 8 do if IsPointBlighted(x, 0) then lo = lo or x; hi = x end end
  out(fmt("Pathing-26 blighted along y 0 from x %s to %s (step 8)", tostring(lo), tostring(hi)))
  row("Pathing-26 on the blight, Ziggurat uzig x:", aco, "uzig", zig, {})
  row("Pathing-26 on the blight, Ziggurat uzig y -64 x:", aco, "uzig", xs({-256, -192, -128, -64, 0, 64, 128, 192, 256}, -64), {})
  row("Pathing-26 on the blight, Ziggurat uzig y 64 x:", aco, "uzig", xs({-256, -192, -128, -64, 0, 64, 128, 192, 256}, 64), {})
  row("Pathing-26 on the blight, Farm x:", peas, "hhou", xs({-256, -128, 0, 128, 256, 384}, 0), {})
  row("Pathing-26 on the blight, Necropolis unpl x:", aco, "unpl", xs({-256, -128, 0, 128, 256}, 0), {})
end)
step(function() SetBlight(p, 0, 0, 192, false) end)
step(function()
  row("Pathing-26 no blight, Ziggurat uzig x:", aco, "uzig", xs({-256, -128, 0, 128, 256}, 0), {})
  out(fmt("Pathing-26 blight left at 0,16: %s", tf(IsPointBlighted(0, 16))))
end)

-- Pathing-28: the Town Hall and a gold mine, centre to centre, the Town Hall at -256,0
local HALL = {-256, 0}
local function mine(label, builder, id, kind, owner, ds, vertical)
  local items = {}
  for _, d in ipairs(ds) do
    local m
    step(function() m = vertical and mk(owner, kind, HALL[1], d) or mk(owner, kind, HALL[1] - d, 0) end)
    step(function() items[#items + 1] = fmt("%d:%s", d, tf(ask(builder, id, HALL[1], HALL[2]))) end)
    step(function() RemoveUnit(m) end)
  end
  step(function() emit(fmt("Pathing-28 %s: %s with a %s %s, distance:answer", label, id, kind, vertical and "above" or "to the left"), items) end)
end
local D = {700, 740, 748, 749, 750, 760, 767, 768, 769, 780, 800}
mine("Town Hall", peas, "htow", "ngol", NP, D)
mine("Great Hall", peon, "ogre", "ngol", NP, D)
mine("Town Hall", peas, "htow", "ngol", NP, {749, 768}, true)
mine("Town Hall, Haunted mine", peas, "htow", "ugol", NP, {749, 767, 768, 769})
mine("Town Hall, Entangled mine", peas, "htow", "egol", NP, {749, 767, 768, 769})
mine("Town Hall, other player's mine", peas, "htow", "ngol", p1, {749, 768})
mine("Necropolis", aco, "unpl", "ngol", NP, {200, 300, 400, 500, 512, 576, 640, 700, 768})
mine("Tree of Life", wisp, "etol", "ngol", NP, {200, 300, 400, 500, 512, 576, 640, 700, 768})

TimerStart(CreateTimer(), 13, false, guard(function()
  local i = 0
  TimerStart(CreateTimer(), 0.1, true, guard(function()
    i = i + 1
    local f = Q[i]
    if f then f() else PauseTimer(GetExpiredTimer()) done() end
  end))
end))
