-- Loucetios : auto-test des options graphiques.
-- Ce fichier est ajoute par Loucetios pour un seul lancement de DCS et s'efface des qu'il est lu.
-- Sans ordre recent de Loucetios, il ne fait rien. Il ne modifie ni le jeu, ni sa vitesse.
-- Idee et calcul de la camera : DCS Graphics Optimizer (Fox3 Managed Solutions, licence MIT).
local lfs = require('lfs')
local ROOT = lfs.writedir()
local ORDER, RESULT = ROOT .. 'Logs/loucetios-autotest-ordre.txt', ROOT .. 'Logs/loucetios-autotest-resultat.tsv'
local LEAD, SECONDS = 4, 12
local LOAD_LIMIT, STOP_LIMIT, ORDER_LIMIT = 420, 90, 180

pcall(function() os.remove(ROOT .. 'Scripts/Hooks/loucetios_autotest.lua') end)

local function out(...)
    local f = io.open(RESULT, 'a')
    if f then f:write(table.concat({ ... }, '\t'), '\n') f:close() end
end

local function literal(s)
    if s == 'true' then return true elseif s == 'false' then return false end
    return tonumber(s) or s:match('^"([%w%.]*)"$')
end

-- Un ordre : en-tete, heure limite, numero, essai avec son niveau de charge ou fin, puis une option par ligne et FIN.
local function read()
    local f = io.open(ORDER, 'r')
    if not f then return end
    local lines = {}
    for l in f:lines() do lines[#lines + 1] = (l:gsub('\r$', '')) end
    f:close()
    if lines[1] ~= 'LOUCETIOS-ORDRE 1' or lines[#lines] ~= 'FIN' then return end
    local limit, n = tonumber(lines[2]), tonumber(lines[3])
    if not limit or not n or os.time() > limit then return end
    local o = { n = n, stop = lines[4] == 'fin', level = tonumber(lines[4]:match('^essai ([0-3])$')), set = {} }
    if not o.stop and not o.level then return end
    for i = 5, #lines - 1 do
        local k, v = lines[i]:match('^(graphics%.%w[%w_]*)\t(.+)$')
        if k then v = literal(v) end
        if not k or v == nil then return end
        o.set[k] = v
    end
    return o
end

local first = read()
if not first or first.stop then return end

-- x vers le nord, z vers l'est. Chaque scene suit le meme trajet a chaque essai.
local CALM = {
    { name = 'ville', x = -353000, z = 618300, y = 350, dx = 113.9, dz = 51.5, tilt = -0.14 },
    { name = 'aerodrome', cx = -355962, cz = 618097, y = 19, radius = 32 },
    { name = 'nuages', x = -335800, z = 647400, y = 4400, dx = 191.5, dz = 82, tilt = 0 },
}
-- Memes positions que dans missions/generer.py. ground : hauteur au-dessus du sol. speed : la camera suit les avions.
local HEAVY = {
    { name = 'bataille', x = -281725, z = 646580, y = 73, ground = 60, dx = -3.3, dz = 39.9, tilt = -0.12 },
    { name = 'flotte', x = -310500, z = 590000, y = 70, dx = 40, dz = 0, tilt = -0.08 },
    { name = 'patrouilles', x = -300000, z = 598300, y = 3120, dx = 0, dz = 200, tilt = -0.08, follow = true },
}
local SCENES, settle = CALM, 8

local state, since, order, last = 'menu', os.time(), nil, 0
local ticks, polled, stopped = 0, 0, false
local scene, began, previous, frames, wall, checked, ready, dismissed

local function clock() return DCS.getRealTime and DCS.getRealTime() or os.clock() end
local function go(s) state, since = s, os.time() out('E', last, s) end
local function quit(why)
    if state == 'fin' then return end
    if why then out('X', last, why) end
    go('fin')
    DCS.exitProcess()
end

local function same(a, b)
    if type(a) == 'number' and type(b) == 'number' then return math.abs(a - b) < 1e-4 end
    return a == b
end

-- Passe par les modules d'options de DCS, comme son propre menu, puis relit chaque valeur.
local function apply(set)
    local bad = {}
    local ok, editor = pcall(require, 'optionsEditor')
    if ok and type(editor) == 'table' and editor.setOption and editor.getOption then
        for k, v in pairs(set) do
            local done = pcall(editor.setOption, k, v)
            local good, now = pcall(editor.getOption, k)
            if not done or not good or not same(now, v) then bad[#bad + 1] = k end
        end
    else
        local good, data = pcall(require, 'Options.Data')
        if not good or type(data) ~= 'table' or not data.setGraphics then return 'module' end
        for k, v in pairs(set) do
            local name = k:sub(10)
            pcall(data.setGraphics, name, v)
            local read_, now = pcall(data.getGraphics, name)
            if not read_ or not same(now, v) then bad[#bad + 1] = k end
        end
        if not pcall(data.saveChanges) then return 'enregistrement' end
    end
    return table.concat(bad, ',')
end

local function camera(s, t)
    local px, pz, fx, fy, fz
    if s.radius then
        local a = 0.6 + t * 0.12
        px, pz = s.cx + s.radius * math.cos(a), s.cz + s.radius * math.sin(a)
        fx, fy, fz = s.cx - px, -7, s.cz - pz
    else
        if s.follow then t = DCS.getModelTime() end
        px, pz = s.x + s.dx * t, s.z + s.dz * t
        local l = math.sqrt(s.dx ^ 2 + s.dz ^ 2)
        fx, fy, fz = s.dx / l, s.tilt, s.dz / l
    end
    local l = math.sqrt(fx * fx + fy * fy + fz * fz)
    fx, fy, fz = fx / l, fy / l, fz / l
    local r = math.sqrt(fx * fx + fz * fz)
    local y = s.y
    if s.ground then
        local ok, h = pcall(Export.LoGetAltitude, px, pz)
        if ok and type(h) == 'number' then y = h + s.ground end
    end
    local rx, rz = -fz / r, fx / r
    Export.LoSetCameraPosition({ x = { x = fx, y = fy, z = fz }, y = { x = -rz * fy, y = rz * fx - rx * fz, z = rx * fy }, z = { x = rx, y = 0, z = rz }, p = { x = px, y = y, z = pz } })
    return px, pz
end

local function menu()
    if os.time() == polled then return end
    polled = os.time()
    if polled - since > ORDER_LIMIT then return quit('attente') end
    local o = read()
    if not o or o.n <= last then return end
    last, order = o.n, o
    if o.stop then return quit() end
    local bad = apply(o.set)
    if bad ~= '' then out('R', last, bad) return end
    go('charge')
    -- Les missions chargees ont besoin de plus de temps : les combats doivent avoir commence.
    SCENES, settle = o.level == 0 and CALM or HEAVY, o.level == 0 and 8 or 25
    local ok, started = pcall(DCS.startMission, ROOT .. 'Missions/loucetios_autotest' .. (o.level == 0 and '' or '_' .. o.level) .. '.miz')
    if not ok or started == false then quit('mission') end
end

local function leave(done)
    if done then out('F', last) end
    stopped = false
    go('arret')
    pcall(DCS.stopMission)
end

local function fly(t)
    if not ready then
        -- La scene peut s'ouvrir en pause, derriere le briefing.
        if os.time() ~= polled then
            polled = os.time()
            if not dismissed then
                dismissed = true
                pcall(function() net.dostring_in('gui', "if BriefingDialog and BriefingDialog.getVisible() then BriefingDialog.Fly_onChange() end return ''") end)
            end
            pcall(DCS.setPause, false)
            pcall(Export.LoSetCommand, 16) -- camera libre
        end
        pcall(camera, SCENES[1], 0)
        if (DCS.getModelTime() or 0) > 0.5 then ready = t go('prepare') elseif os.time() - since > LOAD_LIMIT then quit('pause') end
        return
    end
    if not scene then
        pcall(camera, SCENES[1], 0)
        if t - ready < settle then return end
        scene, began, frames, previous, checked = 1, t, {}, nil, false
        go(SCENES[1].name)
    end
    local ok, x, z = pcall(camera, SCENES[scene], t - began)
    if not ok then return quit('camera') end
    if t - began < LEAD then return end
    if previous then frames[#frames + 1] = string.format('%.2f', (t - previous) * 1000) else wall = os.time() end
    previous = t
    if not checked and #frames == 5 then
        checked = true
        local good, c = pcall(Export.LoGetCameraPosition)
        if not good or type(c) ~= 'table' or not c.p or math.abs(c.p.x - x) + math.abs(c.p.z - z) > 1000 then return quit('camera') end
    end
    if t - began < LEAD + SECONDS then return end
    out('S', last, SCENES[scene].name, wall, os.time(), table.concat(frames, ','))
    if scene == #SCENES then return leave(true) end
    scene, began, frames, previous, checked = scene + 1, t, {}, nil, false
    go(SCENES[scene].name)
end

local function tick(simulation)
    if state == 'fin' then return end
    if state == 'menu' then
        ticks = ticks + 1
        if ticks > 60 then menu() end
    elseif state == 'charge' then
        if os.time() - since > LOAD_LIMIT then quit('chargement') end
    elseif state == 'arret' then
        if stopped and os.time() - since >= 3 then ticks = 0 go('menu') elseif os.time() - since > STOP_LIMIT then quit('arret') end
    elseif simulation then
        fly(clock())
        if state ~= 'fin' and state ~= 'arret' and os.time() ~= polled and ready then
            polled = os.time()
            local o = read()
            if o and o.stop then quit() end
        end
    end
end

local function safe(simulation)
    local ok, err = pcall(tick, simulation)
    if not ok then quit('script ' .. tostring(err):gsub('%c', ' ')) end
end

local callbacks = {}
function callbacks.onSimulationStart()
    if state ~= 'charge' then return end
    scene, ready, dismissed, polled = nil, nil, false, 0
    go('ouverture')
end
function callbacks.onSimulationFrame() safe(true) end
function callbacks.onSimulationStop()
    if state == 'arret' then stopped = true elseif state ~= 'fin' and state ~= 'menu' and state ~= 'charge' then quit('interrompu') end
end
DCS.setUserCallbacks(callbacks)

-- Au menu, aucune simulation n'appelle le script : passer par les images de l'interface.
pcall(function()
    local manager, gui = require('UpdateManager'), require('dxgui')
    if gui.SetupApplicationUpdateCallback then gui.SetupApplicationUpdateCallback() end
    manager.add(function() safe(false) return false end)
end)
go('menu')
