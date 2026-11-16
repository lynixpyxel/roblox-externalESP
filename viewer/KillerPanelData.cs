using System.Text.Json.Serialization;

namespace EntityViewer;

public sealed class KillerPanelData
{
    // === MAP ===
    [JsonPropertyName("mapName")]     public string MapName     { get; set; } = "Unknown";
    [JsonPropertyName("mapSource")]   public string MapSource   { get; set; } = "Idle";
    [JsonPropertyName("mapPhase")]    public string MapPhase    { get; set; } = "";
    [JsonPropertyName("mapTimeLeft")] public float? MapTimeLeft { get; set; }

    // === KILLER ===
    [JsonPropertyName("killerType")]       public string KillerType       { get; set; } = "";
    [JsonPropertyName("killerTypeDisplay")]public string KillerTypeDisplay{ get; set; } = "";
    [JsonPropertyName("killerSource")]     public string KillerSource     { get; set; } = "";
    [JsonPropertyName("killerPlayer")]     public string KillerPlayer     { get; set; } = "";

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
    [JsonPropertyName("ready")]     public bool?  Ready     { get; set; } // true/false/null
    [JsonPropertyName("progress")]  public float  Progress  { get; set; } // 0..1
    [JsonPropertyName("remaining")] public float  Remaining { get; set; } // detik
}