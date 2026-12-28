-- Loucetios : mesure et pause des scripts d'export.
-- Ce fichier est genere par Loucetios. Les autres scripts ne sont jamais modifies.
local OFF = {
--OFF--
}
local MEASURE = false --MEASURE--

local NAMES = { 'LuaExportStart', 'LuaExportStop', 'LuaExportBeforeNextFrame', 'LuaExportAfterNextFrame', 'LuaExportActivityNextEvent' }
local G, raw, clock, inside = _G, dofile, os.clock, false
local stats, order, stack, depth, since = {}, {}, {}, 0, os.clock()
local target

local function pack(...) return { n = select('#', ...), ... } end

local function key(path)
    return tostring(path):gsub('\\', '/'):gsub('/+', '/'):lower():match('/scripts/(.+)$')
end

local function flush(now)
    local f = target and io.open(target, 'a')
    if f then
        local span = math.floor((now - since) * 1000 + 0.5)
        for _, name in ipairs(order) do
            local s = stats[name]
            f:write('S\t', os.time(), '\t', span, '\t', name, '\t', string.format('%d\t%d\t%d', s.ms, s.calls, s.max), '\n')
            s.ms, s.calls, s.max = 0, 0, 0
        end
        f:close()
    end
    since = now
end

-- Temps propre a chaque script : le temps passe dans un autre script appele a la suite est retire.
local function wrap(name, f)
    local s = stats[name]
    if not s then
        s = { ms = 0, calls = 0, max = 0 }
        stats[name] = s
        order[#order + 1] = name
    end
    return function(...)
        depth = depth + 1
        local level, start = depth, clock()
        stack[level] = 0
        local r = pack(pcall(f, ...))
        local now = clock()
        local total = (now - start) * 1000
        local own = total - stack[level]
        depth = level - 1
        if depth > 0 then stack[depth] = stack[depth] + total end
        s.ms, s.calls = s.ms + own, s.calls + 1
        if own > s.max then s.max = own end
        if depth == 0 and now - since >= 5 then pcall(flush, now) end
        if not r[1] then error(r[2], 0) end
        return unpack(r, 2, r.n)
    end
end

if MEASURE then
    pcall(function()
        target = require('lfs').writedir() .. 'Logs/loucetios-scripts-' .. os.date('%Y%m%d-%H%M%S') .. '.tsv'
        local f = io.open(target, 'w')
        if f then f:write('LOUCETIOS-SCRIPTS 1\n') f:close() else target = nil end
    end)
end

function dofile(path, ...)
    local name = not inside and key(path)
    if not name then return raw(path, ...) end
    if OFF[name] then return end
    if not MEASURE then return raw(path, ...) end
    local before = {}
    for _, n in ipairs(NAMES) do before[n] = G[n] end
    inside = true
    local r = pack(pcall(raw, path, ...))
    inside = false
    for _, n in ipairs(NAMES) do
        if type(G[n]) == 'function' and G[n] ~= before[n] then G[n] = wrap(name, G[n]) end
    end
    if not r[1] then error(r[2], 0) end
    return unpack(r, 2, r.n)
end
