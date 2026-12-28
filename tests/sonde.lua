-- lua5.1 tests/sonde.lua : vérifie les deux scripts de mesure avec une horloge simulée.
local now, files = 0, {}
os.clock = function() return now end
io.open = function(name, mode)
    if mode == 'w' then files[name] = '' end
    return { write = function(_, ...) files[name] = (files[name] or '') .. table.concat({ ... }) return true end, flush = function() end, close = function() end }
end
package.loaded.lfs = { writedir = function() return 'S:\\DCS\\' end }
lfs = package.loaded.lfs
local function one(prefix) for n, v in pairs(files) do if n:find(prefix, 1, true) then return v end end end

-- Images : 30 images de 20 ms, une pause, puis 60 images de 10 ms
local cb
DCS = { setUserCallbacks = function(c) cb = c end, getMissionName = function() return 'a\tb' end, isMultiplayer = function() return true end }
assert(loadfile('lua/loucetios_mesure.lua'))()
cb.onSimulationFrame()
cb.onSimulationStart()
for _ = 1, 101 do cb.onSimulationFrame() now = now + 0.02 end
cb.onSimulationPause() now = now + 50 cb.onSimulationResume()
for _ = 1, 100 do cb.onSimulationFrame() now = now + 0.01 end
cb.onSimulationStop()
local sum, count = 0, 0
for line in one('fps'):gmatch('[^\n]+') do
    local list = line:match('^F\t%d+\t(.+)$')
    if list then for v in list:gmatch('%d+') do sum, count = sum + v, count + 1 end end
end
assert(count == 199 and sum == 100 * 20 + 99 * 10, count .. ' ' .. sum)
assert(one('fps'):find('mission\ta b\nmulti\ttrue', 1, true))

-- Scripts : a (3 ms), puis b (5 ms) qui appelle a, puis c en pause, puis d qui échoue
local src = assert(io.input('lua/loucetios_export.lua')):read('*a')
src = src:gsub('%-%-OFF%-%-', '    ["x/c.lua"] = true,'):gsub('MEASURE = false', 'MEASURE = true')
local bodies = {
    ['S:\\DCS\\Scripts/a.lua'] = function() function LuaExportActivityNextEvent(t) now = now + 0.003 return t + 1, 'fin' end end,
    ['S:\\DCS\\Scripts\\x\\b.lua'] = function()
        dofile('S:\\DCS\\Scripts\\x\\lib.lua')
        local prev = LuaExportActivityNextEvent
        function LuaExportActivityNextEvent(t) now = now + 0.005 return prev(t) end
    end,
    ['S:\\DCS\\Scripts\\x\\lib.lua'] = function() lib = true end,
    ['S:\\DCS\\Scripts\\x\\c.lua'] = function() error('ne doit pas être chargé') end,
    ['S:\\DCS\\Scripts\\d.lua'] = function() function LuaExportStop() error('panne', 0) end end,
}
dofile = function(p) return bodies[p]() end
assert(loadstring(src))()
for _, p in ipairs({ 'S:\\DCS\\Scripts/a.lua', 'S:\\DCS\\Scripts\\x\\b.lua', 'S:\\DCS\\Scripts\\x\\c.lua', 'S:\\DCS\\Scripts\\d.lua' }) do dofile(p) end
assert(lib)
for i = 1, 100 do local a, b = LuaExportActivityNextEvent(i) assert(a == i + 1 and b == 'fin') now = now + 0.092 end
local ok, err = pcall(LuaExportStop)
assert(not ok and err == 'panne')
local ms = {}
for name, v, calls, max in one('scripts'):gmatch('S\t%d+\t%d+\t(%S+)\t(%d+)\t(%d+)\t(%d+)') do ms[name] = (ms[name] or 0) + v / calls * (calls + 0 > 0 and 1 or 0) if name == 'a.lua' then assert(max == '3' or max == '2') end end
assert(math.abs(ms['a.lua'] - 3) < 0.1 and math.abs(ms['x/b.lua'] - 5) < 0.1, tostring(ms['a.lua']))
print('sondes Lua : OK')
