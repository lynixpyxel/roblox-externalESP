using System.Text.Json.Serialization;

namespace EntityViewer;

public sealed class KillerPanelData
{
    // === MAP ===
    [JsonPropertyName("mapName")]     public string  MapName     { get; set; } = "Unknown";
    [JsonPropertyName("mapSource")]   public string  MapSource   { get; set; } = "Idle";
    [JsonPropertyName("mapPhase")]    public string  MapPhase    { get; set; } = "";
    [JsonPropertyName("mapTimeLeft")] public float?  MapTimeLeft { get; set; }

    // === KILLER ===
    [JsonPropertyName("killerType")]        public string KillerType        { get; set; } = "";
    [JsonPropertyName("killerTypeDisplay")] public string KillerTypeDisplay { get; set; } = "";
    [JsonPropertyName("killerSource")]      public string KillerSource      { get; set; } = "";
    [JsonPropertyName("killerPlayer")]      public string KillerPlayer      { get; set; } = "";

    // === RANK: Level / MMR / ELO ===
    [JsonPropertyName("playerLevel")]             public float?  PlayerLevel             { get; set; }
    [JsonPropertyName("playerExp")]               public float?  PlayerExp               { get; set; }
    [JsonPropertyName("playerKillerMmr")]         public float?  PlayerKillerMmr         { get; set; }
    [JsonPropertyName("playerSurvivorMmr")]       public float?  PlayerSurvivorMmr       { get; set; }
    [JsonPropertyName("playerSelectedKiller")]    public string? PlayerSelectedKiller    { get; set; }
    [JsonPropertyName("playerSelectedKillerMmr")] public float?  PlayerSelectedKillerMmr { get; set; }
    [JsonPropertyName("playerSelectedKillerElo")] public float?  PlayerSelectedKillerElo { get; set; }
    [JsonPropertyName("playerSurvivorElo")]       public float?  PlayerSurvivorElo       { get; set; }
    [JsonPropertyName("playerRankedChange")]      public float?  PlayerRankedChange      { get; set; }
    [JsonPropertyName("playerRankedAfter")]       public float?  PlayerRankedAfter       { get; set; }
    [JsonPropertyName("playerRankedPlaced")]      public bool?   PlayerRankedPlaced      { get; set; }

    // === LISTS ===
    [JsonPropertyName("perks")]     public List<KillerPerk>     Perks     { get; set; } = new();
    [JsonPropertyName("status")]    public List<KillerStatus>   Status    { get; set; } = new();
    [JsonPropertyName("cooldowns")] public List<KillerCooldown> Cooldowns { get; set; } = new();
}

public sealed class KillerPerk
{
    [JsonPropertyName("name")]  public string  Name  { get; set; } = "";
    [JsonPropertyName("level")] public string? Level { get; set; }
}

public sealed class KillerStatus
{
    [JsonPropertyName("name")]       public string Name       { get; set; } = "";
    [JsonPropertyName("value")]      public string Value      { get; set; } = "";
    [JsonPropertyName("isPositive")] public bool   IsPositive { get; set; }
}

public sealed class KillerCooldown
{
    [JsonPropertyName("name")]      public string Name      { get; set; } = "";
    [JsonPropertyName("text")]      public string Text      { get; set; } = "—";
    [JsonPropertyName("ready")]     public bool?  Ready     { get; set; }
    [JsonPropertyName("progress")]  public float  Progress  { get; set; }
    [JsonPropertyName("remaining")] public float  Remaining { get; set; }
}