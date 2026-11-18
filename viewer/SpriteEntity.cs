using System.Text.Json.Serialization;

namespace EntityViewer;

public class SpriteEntity
{
    [JsonPropertyName("type")]        public string Type        { get; set; } = "player";
    [JsonPropertyName("name")]        public string Name        { get; set; } = string.Empty;
    [JsonPropertyName("displayName")] public string DisplayName { get; set; } = string.Empty;
    [JsonPropertyName("progress")]    public float  Progress    { get; set; }
    [JsonPropertyName("x")]           public float  X           { get; set; }
    [JsonPropertyName("y")]           public float  Y           { get; set; }
    [JsonPropertyName("headY")]       public float  HeadY       { get; set; }
    [JsonPropertyName("footY")]       public float  FootY       { get; set; }
    [JsonPropertyName("distance")]    public float  Distance    { get; set; }
    [JsonPropertyName("health")]      public float  Health      { get; set; }
    [JsonPropertyName("maxHealth")]   public float  MaxHealth   { get; set; } = 100f;
    [JsonPropertyName("r")]           public int    R           { get; set; } = 255;
    [JsonPropertyName("g")]           public int    G           { get; set; } = 255;
    [JsonPropertyName("b")]           public int    B           { get; set; } = 255;
    [JsonPropertyName("sameTeam")]    public bool   SameTeam    { get; set; }
}