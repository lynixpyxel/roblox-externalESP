-- =========================================================
-- Test entity producer
-- Mengirim JSON ke local overlay app (EntityViewer)
-- Endpoint: POST http://127.0.0.1:25565/entities
-- =========================================================

local HttpService = game:GetService("HttpService")

local ENDPOINT = "http://127.0.0.1:25565/entities"
local RATE     = 1 / 30   -- 30 Hz

-- Pilih helper yang tersedia (executor pakai `request`, Studio pakai HttpService)
local function post(url, body)
    if typeof(request) == "function" then
        request({
            Url     = url,
            Method  = "POST",
            Headers = { ["Content-Type"] = "application/json" },
            Body    = body,
        })
    else
        HttpService:PostAsync(url, body, Enum.HttpContentType.ApplicationJson)
    end
end

local t = 0
task.spawn(function()
    while true do
        t += RATE

        local cx, cy = 640, 360   -- pusat (sesuaikan dengan resolusi layar Anda)

        local entities = {
            {
                id        = "ent-1",
                label     = "Entity A",
                x         = cx + math.cos(t)       * 240,
                y         = cy + math.sin(t)       * 180,
                distance  = 20 + math.abs(math.sin(t)) * 30,
                health    = 100,
                maxHealth = 100,
                r = 255, g = 60, b = 60,
                team = "red",
            },
            {
                id        = "ent-2",
                label     = "Entity B",
                x         = cx + math.cos(t + math.pi) * 200,
                y         = cy + math.sin(t * 1.5)     * 150,
                distance  = 15 + math.abs(math.cos(t)) * 25,
                health    = 35,
                maxHealth = 100,
                r = 60, g = 150, b = 255,
                team = "blue",
            },
        }

        local ok, err = pcall(post, ENDPOINT, HttpService:JSONEncode(entities))
        if not ok then
            warn("[producer] POST gagal:", err)
        end

        task.wait(RATE)
    end
end)

print("[producer] started →", ENDPOINT)