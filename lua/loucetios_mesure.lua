-- Loucetios : mesure des images par seconde.
-- Ce fichier est ajoute et retire par Loucetios. Il lit seulement l'heure a chaque image
-- et l'ecrit dans Saved Games\DCS\Logs. Il ne modifie ni le jeu, ni la mission.
local ok, err = pcall(function()
    local lfs = require('lfs')
    local clock = os.clock
    local file, last, frames, n, since = nil, nil, {}, 0, 0

    local function flush(now)
        if file and n > 0 then
            file:write('F\t', os.time(), '\t', table.concat(frames, ',', 1, n), '\n')
            file:flush()
        end
        n, since = 0, now or clock()
    end

    local function close()
        if file then
            flush()
            file:close()
        end
        file, last = nil, nil
    end

    local function text(f)
        local good, v = pcall(f)
        return good and tostring(v):gsub('%c', ' ') or ''
    end

    local callbacks = {}
    function callbacks.onSimulationStart()
        pcall(function()
            close()
            file = io.open(lfs.writedir() .. 'Logs/loucetios-fps-' .. os.date('%Y%m%d-%H%M%S') .. '.tsv', 'w')
            if not file then return end
            file:write('LOUCETIOS-FPS 1\n')
            file:write('mission\t', (text(DCS.getMissionName)), '\n')
            file:write('multi\t', (text(DCS.isMultiplayer)), '\n')
            n, since = 0, clock()
        end)
    end
    function callbacks.onSimulationFrame()
        if not file then return end
        local now = clock()
        if last then
            n = n + 1
            frames[n] = math.floor((now - last) * 1000 + 0.5)
        end
        last = now
        if now - since >= 1 then
            if not pcall(flush, now) then file = nil end
        end
    end
    function callbacks.onSimulationPause() last = nil end
    function callbacks.onSimulationResume() last = nil end
    function callbacks.onSimulationStop() pcall(close) end
    DCS.setUserCallbacks(callbacks)
end)
if not ok and log and log.write then log.write('LOUCETIOS', log.ERROR, tostring(err)) end
