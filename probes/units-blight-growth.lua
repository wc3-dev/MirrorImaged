-- How far and how fast the blight of a building with Blight Growth spreads, and where a Crypt is taken on it. On a 64 by 64 map with no
-- pathing file and no trees (edge tiles past x -3328 and 3328, y -3584 and 3072), three buildings 3,200 or more apart, each read out to
-- 1,408, so that no reading reaches another's:
--   N  a Necropolis (Abgl, 960 in the data) made with CreateUnit at -1600, -1600;
--   Z  a Ziggurat (Abgs, 768) made with CreateUnit at 1632, 1632;
--   C  a Necropolis an acolyte builds at 1600, -1600, its progress set to 100 six seconds after its construct start event.
-- Blight is read with IsPointBlighted at the middles of 32 cells, every 0.1 s for 10 s and every 0.5 s after. A reach line is printed when
-- a reach changes: for each direction (+x, -x, +y, -y along the axis, and the two diagonals ++ and --) `first/last`, the offsets (16 + 32 k
-- on each axis that moves) of the first cell with no blight and of the last with it, `-` for none. A shape line gives rows of cells by
-- their middle's y offset: the lowest and highest x offset with blight, and `h` with the number of cells without it between them.
-- Each Crypt order is stopped at once, which gives its cost back, and prints the offset from the Necropolis, how far its farthest cell's
-- middle is, the answer, and how many of its 144 cells have no blight and the nearest of them; the gold before and after a set shows that
-- no order left anything behind. The end starts when nothing has changed for 8 s, at 45 s at the latest (50 s if the readings stopped).
-- The Crypt orders and each shape run in a timer callback of their own, all started together, so one the game stops doesn't stop the
-- next; each prints `ran`, its name and the times it began and ended. At 60 s a watchdog writes the lines so far if the end didn't.
local p = Player(0)
local fmt = string.format
SetPlayerState(p, PLAYER_STATE_RESOURCE_GOLD, 100000)
SetPlayerState(p, PLAYER_STATE_RESOURCE_LUMBER, 100000)
local FAR = 1408
local clock = CreateTimer()
TimerStart(clock, 1000, false, nil)
local function now() return TimerGetElapsed(clock) end

local ended = false
local function finish(why)
  if ended then return end
  ended = true
  out(fmt("end %.2f %s", now(), why))
  done()
end
-- A part that fails prints its error and the rest goes on
local function part(name, f)
  local ok, problem = pcall(f)
  if not ok then out(("part " .. name .. " failed: " .. tostring(problem)):gsub("[\r\n]", " "):sub(1, 200)) end
end
TimerStart(CreateTimer(), 60, false, guard(function() finish("by the watchdog") end))

-- Each step in a callback of its own, 0.1 s apart, the first one `first` seconds from now
local function steps(first, list)
  for i, step in ipairs(list) do
    TimerStart(CreateTimer(), first + (i - 1) * 0.1, false, guard(function()
      if ended then return end
      local t0 = now()
      part(step[1], step[2])
      if not ended then out(fmt("ran %s from %.2f to %.2f", step[1], t0, now())) end
    end))
  end
end

local areas = {}
local order = { "N", "Z", "C" }
local DIRECTIONS = { { "+x", 1, 0 }, { "-x", -1, 0 }, { "+y", 0, 1 }, { "-y", 0, -1 }, { "++", 1, 1 }, { "--", -1, -1 } }

-- The reach in each direction as text; an axis is read along the cells just above or right of it
local function reach(a)
  local s = {}
  for _, d in ipairs(DIRECTIONS) do
    local first, last
    for at = 16, FAR, 32 do
      local x = a.x + (d[2] == 0 and 16 or d[2] * at)
      local y = a.y + (d[3] == 0 and 16 or d[3] * at)
      if IsPointBlighted(x, y) then last = at elseif not first then first = at end
    end
    s[#s + 1] = fmt("%s %s/%s", d[1], first or "-", last or "-")
  end
  return table.concat(s, " ")
end

local function shape(name, label)
  local a = areas[name]
  local line, total = fmt("shape %s %s", name, label), 0
  local head = line
  for dy = 16 - FAR, FAR - 16, 32 do
    local lo, hi, n
    n = 0
    for dx = 16 - FAR, FAR - 16, 32 do
      if IsPointBlighted(a.x + dx, a.y + dy) then
        lo = lo or dx
        hi = dx
        n = n + 1
      end
    end
    if lo then
      total = total + n
      local holes = (hi - lo) // 32 + 1 - n
      local item = fmt(" %d:%d..%d%s", dy, lo, hi, holes > 0 and "h" .. holes or "")
      if #line + #item > 230 then
        out(line)
        line = head
      end
      line = line .. item
    end
  end
  out(line)
  out(fmt("%s cells %d", head, total))
end

-- Crypt orders round N: along x, along the diagonal, and past the shape one was really built at (256, 576), all clear of its cells
local OFFSETS = {}
for dx = 448, 1024, 64 do OFFSETS[#OFFSETS + 1] = { dx, 0 } end
for d = 448, 704, 64 do OFFSETS[#OFFSETS + 1] = { d, d } end
for dy = 448, 832, 64 do OFFSETS[#OFFSETS + 1] = { 256, dy } end
local asker = CreateUnit(p, FourCC("uaco"), -2400, 2400, 270)

local function crypts(label)
  local a = areas.N
  local before = fmt("%d/%d", GetPlayerState(p, PLAYER_STATE_RESOURCE_GOLD), GetPlayerState(p, PLAYER_STATE_RESOURCE_LUMBER))
  local t0, left = now(), 0
  for _, o in ipairs(OFFSETS) do
    local far, dry, near = 0, 0, nil
    for cx = -176, 176, 32 do
      for cy = -176, 176, 32 do
        local dx, dy = o[1] + cx, o[2] + cy
        local d = SquareRoot(dx * dx + dy * dy)
        if d > far then far = d end
        if not IsPointBlighted(a.x + dx, a.y + dy) then
          dry = dry + 1
          if not near or d < near then near = d end
        end
      end
    end
    local answer = IssueBuildOrderById(asker, FourCC("usep"), a.x + o[1], a.y + o[2])
    IssueImmediateOrderById(asker, 851972)
    if GetUnitCurrentOrder(asker) ~= 0 then left = left + 1 end
    out(fmt("crypt %s at %d,%d far %.1f %s dry %d nearest %s", label, o[1], o[2], far, tostring(answer), dry, near and fmt("%.1f", near) or "-"))
  end
  out(fmt("crypts %s from %.2f to %.2f resources %s then %d/%d orders left %d", label, t0, now(), before,
    GetPlayerState(p, PLAYER_STATE_RESOURCE_GOLD), GetPlayerState(p, PLAYER_STATE_RESOURCE_LUMBER), left))
end

local function area(name, x, y, from)
  areas[name] = { x = x, y = y, from = from, last = "", changed = from }
end

-- Each area's reach when it has changed; its time is from its building (C's from its start, then from its finish)
local function sample()
  for _, name in ipairs(order) do
    local a = areas[name]
    if a then
      local text = reach(a)
      if text ~= a.last then
        a.last = text
        a.changed = now()
        out(fmt("reach %s %s %.2f %s", name, a.phase or "made", math.max(0, now() - a.from), text))
      end
    end
  end
end

-- Open ground first, so that a reading of no blight is known to be one
part("before", function()
  area("N", -1600, -1600, now())
  area("Z", 1632, 1632, now())
  out(fmt("before N %s", reach(areas.N)))
  out(fmt("before Z %s", reach(areas.Z)))
end)

part("N and Z", function()
  local n = CreateUnit(p, FourCC("unpl"), -1600, -1600, 270)
  local z = CreateUnit(p, FourCC("uzig"), 1632, 1632, 270)
  area("N", GetUnitX(n), GetUnitY(n), now())
  area("Z", GetUnitX(z), GetUnitY(z), now())
  out(fmt("made %.2f N %.0f,%.0f Abgl %d Z %.0f,%.0f Abgs %d asker %.0f,%.0f", now(), GetUnitX(n), GetUnitY(n), GetUnitAbilityLevel(n, FourCC("Abgl")),
    GetUnitX(z), GetUnitY(z), GetUnitAbilityLevel(z, FourCC("Abgs")), GetUnitX(asker), GetUnitY(asker)))
end)

part("C", function()
  local builder = CreateUnit(p, FourCC("uaco"), 1200, -1600, 0)
  local t = CreateTrigger()
  TriggerRegisterPlayerUnitEvent(t, p, EVENT_PLAYER_UNIT_CONSTRUCT_START, nil)
  TriggerAddAction(t, guard(function()
    local b = GetConstructingStructure()
    if GetUnitTypeId(b) ~= FourCC("unpl") or areas.C then return end
    area("C", GetUnitX(b), GetUnitY(b), now())
    areas.C.phase = "building"
    out(fmt("C started %.2f at %.0f,%.0f Abgl %d", now(), GetUnitX(b), GetUnitY(b), GetUnitAbilityLevel(b, FourCC("Abgl"))))
    sample()
    TimerStart(CreateTimer(), 6, false, guard(function()
      out(fmt("C before its finish %.2f %s", now() - areas.C.from, reach(areas.C)))
      UnitSetConstructionProgress(b, 100)
    end))
  end))
  local f = CreateTrigger()
  TriggerRegisterPlayerUnitEvent(f, p, EVENT_PLAYER_UNIT_CONSTRUCT_FINISH, nil)
  TriggerAddAction(f, guard(function()
    local a = areas.C
    if not a or a.phase == "finished" then return end
    out(fmt("C finished %.2f after its start", now() - a.from))
    a.from, a.phase, a.changed, a.last = now(), "finished", now(), ""
    sample()
  end))
  out(fmt("C order %s", tostring(IssueBuildOrderById(builder, FourCC("unpl"), 1600, -1600))))
end)

part("at once", sample)

steps(2.6, {
  { "crypts 2.6", function() crypts("2.6") end },
  { "shape N 2.6", function() shape("N", "2.6") end },
})

-- The end: every area unchanged for 8 s, C's from its finish; or C not finished by 25 s and the others unchanged; or 45 s
local ticks, ending = 0, false
local function finishing(why)
  ending = true
  out(fmt("ending %.2f %s", now(), why))
  local list = { { "crypts end", function() crypts("end") end } }
  for _, name in ipairs(order) do
    list[#list + 1] = { "shape " .. name .. " end", function()
      if areas[name] then shape(name, "end") else out("shape " .. name .. " end left out: it never started") end
    end }
  end
  list[#list + 1] = { "end", function() finish(why) end }
  steps(0.1, list)
end

local ticker = CreateTimer()
local function tick()
  if ended or ending then return end
  ticks = ticks + 1
  part("sample", sample)
  local quiet = now() > 12
  for _, name in ipairs(order) do
    local a = areas[name]
    if name == "C" and (not a or a.phase ~= "finished") then
      if now() < 25 then quiet = false end
    elseif not a or now() - a.changed < 8 then
      quiet = false
    end
  end
  if quiet then
    finishing("when nothing changed")
  elseif now() >= 45 then
    finishing("at 45 s, still changing")
  else
    TimerStart(ticker, ticks < 100 and 0.1 or 0.5, false, guard(tick))
  end
end
TimerStart(ticker, 0.1, false, guard(tick))
-- In case the game stopped the readings' own callback
TimerStart(CreateTimer(), 50, false, guard(function()
  if not ended and not ending then finishing("at 50 s, the readings had stopped") end
end))
