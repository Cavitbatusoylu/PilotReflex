using System.Text.Json.Serialization;

namespace PilotReflexChallenge.Models;

public sealed class EspResponse
{
    [JsonPropertyName("event")]
    public string Event { get; set; } = "";

    [JsonPropertyName("session_id")]
    public uint? SessionId { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("state")]
    public string? State { get; set; }

    [JsonPropertyName("reaction_us")]
    public uint? ReactionUs { get; set; }

    [JsonPropertyName("code")]
    public string? Code { get; set; }

    public decimal? ReactionMs => ReactionUs / 1000m;
}