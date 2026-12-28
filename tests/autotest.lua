-- lua5.1 tests/autotest.lua : joue le script de l'auto-test face à un DCS simulé.
local ROOT = 'S:\\DCS\\'
local ORDER, RESULT = ROOT .. 'Logs/loucetios-autotest-ordre.txt', ROOT .. 'Logs/loucetios-autotest-resultat.tsv'
local files, now, cb, interface, options, sim, exited, pose, calls, paused

local function world(order, faults)
    faults = faults or {}
    files, now, cb, interface, exited, sim, calls = { [ORDER] = order }, 1000, nil, nil, false, nil, {}
    options = { ['graphics.shadows'] = 4, ['graphics.visibRange'] = 'Ultra', ['graphics.Scaling'] = 0.9 }
    os.time = function() return math.floor(now) end
    os.remove = function(p) calls.removed = p files[p] = nil return true end
    io.open = function(name, mode)
        if mode == 'r' then
            if not files[name] then return end
            local text = files[name]
            return { lines = function() return text:gmatch('([^\n]*)\n') end, close = function() end }
        end
        files[name] = files[name] or ''
        return { write = function(_, ...) files[name] = files[name] .. table.concat({ ... }) end, close = function() end }
    end
    package.loaded.lfs = { writedir = function() return ROOT end }
    package.loaded.UpdateManager = { add = function(f) interface = f end }
    package.loaded.dxgui = {}
    package.loaded.optionsEditor = {
        setOption = function(k, v) if not faults.refuse then options[k] = v end end,
        getOption = function(k) return options[k] end,
    }
    net = { dostring_in = function() end }
    Export = {
        LoGetAltitude = function() return 40 end,
        LoSetCommand = function(c) calls.view = c end,
        LoSetCameraPosition = function(p) pose = p end,
        LoGetCameraPosition = function() return faults.camera and { p = { x = 0, y = 0, z = 0 } } or pose end,
    }
    DCS = {
        setUserCallbacks = function(c) cb = c end,
        getRealTime = function() return now end,
        getModelTime = function() return sim and sim.model or 0 end,
        setPause = function(p) paused = p end,
        startMission = function(p) assert(not sim) calls.mission = p sim = { wait = 5, model = 0 } paused = true calls.started = (calls.started or 0) + 1 return true end,
        stopMission = function() if not faults.stuck then sim.stop = true end end,
        exitProcess = function() exited = true end,
    }
    assert(loadfile('lua/loucetios_autotest.lua'))()
end

-- Une image : 5 ms, plus 2 ms par niveau d'ombres.
local function run(seconds, each)
    local stop = now + seconds
    while now < stop and not exited do
        now = now + (5 + 2 * options['graphics.shadows']) / 1000
        if sim and sim.wait > 0 then
            sim.wait = sim.wait - 0.01
            if sim.wait <= 0 then cb.onSimulationStart() end
        elseif sim and sim.stop then sim = nil cb.onSimulationStop()
        elseif sim then if not paused then sim.model = sim.model + 0.01 end cb.onSimulationFrame()
        elseif interface then interface() end
        if each then each() end
    end
end

local function order(n, what, ...) return 'LOUCETIOS-ORDRE 1\n' .. (math.floor(now or 1000) + 900) .. '\n' .. n .. '\n' .. (what == 'essai' and 'essai 0' or what) .. '\n' .. table.concat({ ... }) .. 'FIN\n' end
local function mean(n, scene)
    local list = files[RESULT]:match('S\t' .. n .. '\t' .. scene .. '\t%d+\t%d+\t([^\n]+)')
    local sum, count = 0, 0
    for v in list:gmatch('[^,]+') do sum, count = sum + v, count + 1 end
    return sum / count, count
end

-- Deux essais dans le même DCS, puis la fin
world(order(1, 'essai', 'graphics.shadows\t4\n'))
assert(calls.removed == ROOT .. 'Scripts/Hooks/loucetios_autotest.lua', 'le script reste sur le disque')
run(120)
assert(files[RESULT]:find('F\t1\n', 1, true) and not exited and calls.view == 16)
files[ORDER] = order(2, 'essai', 'graphics.shadows\t1\n', 'graphics.visibRange\t"Low"\n', 'graphics.Scaling\t0.67\n')
run(120)
assert(files[RESULT]:find('F\t2\n', 1, true) and calls.started == 2 and options['graphics.visibRange'] == 'Low' and options['graphics.Scaling'] == 0.67)
for _, s in ipairs({ 'ville', 'aerodrome', 'nuages' }) do
    local a, n = mean(1, s)
    assert(math.abs(a - 13) < 0.05 and n > 800, s .. ' ' .. a .. ' ' .. n)
    assert(math.abs(mean(2, s) - 7) < 0.05)
end
files[ORDER] = order(3, 'fin')
run(10)
assert(exited)

-- Niveau de charge : bonne mission, bonnes scènes, caméra au-dessus du sol puis avec les avions
world(order(1, 'essai 3'))
run(45)
assert(calls.mission == ROOT .. 'Missions/loucetios_autotest_3.miz' and files[RESULT]:find('E\t1\tbataille') and pose.p.y == 100)
run(32)
assert(files[RESULT]:find('E\t1\tpatrouilles') and math.abs(pose.p.z - 598300 - 200 * sim.model) < 1)
run(60)
for _, s in ipairs({ 'bataille', 'flotte', 'patrouilles' }) do assert(math.abs(mean(1, s) - 13) < 0.05) end
files[ORDER] = order(2, 'essai 0')
run(60)
assert(calls.mission == ROOT .. 'Missions/loucetios_autotest.miz' and files[RESULT]:find('E\t2\tville'))

-- Arrêt demandé en plein essai
world(order(1, 'essai'))
run(30)
files[ORDER] = order(2, 'fin')
run(5)
assert(exited and not files[RESULT]:find('F\t1'))

-- Plus aucun ordre : DCS se ferme seul
world(order(1, 'essai'))
run(400)
assert(exited and files[RESULT]:find('X\t1\tattente'))

-- Pannes
world(order(1, 'essai', 'graphics.shadows\t1\n'), { refuse = true }) run(20) assert(files[RESULT]:find('R\t1\tgraphics.shadows'))
world(order(1, 'essai'), { camera = true }) run(60) assert(exited and files[RESULT]:find('X\t1\tcamera'))
world(order(1, 'essai'), { stuck = true }) run(300) assert(exited and files[RESULT]:find('F\t1') and files[RESULT]:find('X\t1\tarret'))

-- Ordre périmé, incomplet ou piégé : le script reste inerte
for _, bad in ipairs({ '', 'LOUCETIOS-ORDRE 1\n500\n1\nessai 0\nFIN\n', 'LOUCETIOS-ORDRE 1\n9999\n1\nessai 4\nFIN\n', 'LOUCETIOS-ORDRE 1\n9999\n1\nessai\nFIN\n', 'LOUCETIOS-ORDRE 1\n9999\n1\nessai 0\n', 'LOUCETIOS-ORDRE 1\n9999\n1\nessai 0\ngraphics.x\tos.exit()\nFIN\n', 'LOUCETIOS-ORDRE 1\n9999\n1\nessai 0\nplugins.x\t1\nFIN\n' }) do
    world(bad)
    assert(not cb and not files[RESULT], bad)
end

-- La caméra forme un repère droit et vise le bon côté
world(order(1, 'essai')) run(25)
local function dot(a, b) return a.x * b.x + a.y * b.y + a.z * b.z end
assert(math.abs(dot(pose.x, pose.y)) < 1e-9 and math.abs(dot(pose.x, pose.z)) < 1e-9 and math.abs(dot(pose.y, pose.y) - 1) < 1e-9 and pose.y.y > 0.9)
print('auto-test Lua : OK')
