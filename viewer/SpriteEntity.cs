using System.Text.Json.Serialization;

namespace EntityViewer;

public class SpriteEntity
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;

    [JsonPropertyName("x")]
    public float X { get; set; }

    [JsonPropertyName("y")]
    public float Y { get; set; }

    [JsonPropertyName("distance")]
    public float Distance { get; set; }

    [JsonPropertyName("health")]
    public float Health { get; set; }

    [JsonPropertyName("maxHealth")]
    public float MaxHealth { get; set; } = 100f;

    [JsonPropertyName("r")]
    public int R { get; set; } = 255;

    [JsonPropertyName("g")]
    public int G { get; set; } = 255;

    [JsonPropertyName("b")]
    public int B { get; set; } = 255;

    [JsonPropertyName("team")]
    public string Team { get; set; } = string.Empty;

    
}
