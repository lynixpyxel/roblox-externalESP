-- ============================================
-- ESP Producer Script (jalankan di Xeno)
-- Kirim data ke external C# app via HTTP
-- ============================================

local CONFIG = {
    ENDPOINT     = "http://127.0.0.1:25565/entities",
    UPDATE_RATE  = 1/60,      -- 60 FPS
    MAX_DISTANCE = 1500,      -- stud
    SAME_TEAM_COLOR = { r = 80, g = 255, b = 80 },   -- hijau
    ENEMY_COLOR     = { r = 255, g = 60, b = 60 },   -- merah
    USE_TEAM_COLOR  = true,   -- kalau true, pakai warna Team asli Roblox
}

local Players     = game:GetService("Players")
local Workspace   = game:GetService("Workspace")
local HttpService = game:GetService("HttpService")
local Camera      = Workspace.CurrentCamera
local LocalPlayer = Players.LocalPlayer

-- ---------- Utils ----------
local function worldToScreen(worldPos)
    local screenPos, onScreen = Camera:WorldToViewportPoint(worldPos)
    return Vector2.new(screenPos.X, screenPos.Y), onScreen, screenPos.Z
end

local function getColorFor(player)
    if CONFIG.USE_TEAM_COLOR and player.Team then
        local c = player.Team.TeamColor.Color
        return math.floor(c.R*255), math.floor(c.G*255), math.floor(c.B*255)
    end
    if player.Team and LocalPlayer.Team and player.Team == LocalPlayer.Team then
        return CONFIG.SAME_TEAM_COLOR.r, CONFIG.SAME_TEAM_COLOR.g, CONFIG.SAME_TEAM_COLOR.b
    end
    return CONFIG.ENEMY_COLOR.r, CONFIG.ENEMY_COLOR.g, CONFIG.ENEMY_COLOR.b
end

-- ---------- Collect ----------
local function collectData()
    local data = {}
    local myPos = nil
    local myChar = LocalPlayer.Character
    if myChar and myChar:FindFirstChild("HumanoidRootPart") then
        myPos = myChar.HumanoidRootPart.Position
    end

    for _, player in ipairs(Players:GetPlayers()) do
        if player ~= LocalPlayer then
            local char = player.Character
            if char then
                local hrp     = char:FindFirstChild("HumanoidRootPart")
                local head    = char:FindFirstChild("Head")
                local humanoid= char:FindFirstChildOfClass("Humanoid")

                if hrp and head and humanoid and humanoid.Health > 0 then
                    local screenPos, onScreen = worldToScreen(head.Position)
                    local distance = myPos and (hrp.Position - myPos).Magnitude or 0

                    if onScreen and distance <= CONFIG.MAX_DISTANCE then
                        local r, g, b = getColorFor(player)
                        table.insert(data, {
                            name        = player.Name,
                            displayName = player.DisplayName,
                            x           = screenPos.X,
                            y           = screenPos.Y,
                            distance    = math.floor(distance),
                            health      = humanoid.Health,
                            maxHealth   = humanoid.MaxHealth,
                            r = r, g = g, b = b,
                            sameTeam    = (player.Team ~= nil and player.Team == LocalPlayer.Team),
                        })
                    end
                end
            end
        end
    end
    return data
end


local function sendData(data)
    local json = HttpService:JSONEncode(data)
    
    request({
        Url     = "http://127.0.0.1:25565/entities",
        Method  = "POST",
        Headers = { ["Content-Type"] = "application/json" },
        Body    = json,
    })
end

-- ---------- Loop ----------
task.spawn(function()
    while task.wait(CONFIG.UPDATE_RATE) do
        pcall(function()
            sendData(collectData())
        end)
    end
end)

print("[ESP] Producer started -> " .. CONFIG.ENDPOINT)