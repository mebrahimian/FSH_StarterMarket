using System.Text.Json.Serialization;

namespace FSH.Modules.MarketIntelligence.Services.Tsetmc;

public sealed class EtfNavResponse
{
    [JsonPropertyName("etf")]
    public EtfNavDto? Item { get; init; }
}

public sealed class EtfNavDto
{
    [JsonPropertyName("insCode")]
    public string? InsCode { get; init; }

    [JsonPropertyName("deven")]
    public int? DEven { get; init; }

    [JsonPropertyName("hEven")]
    public int? HEven { get; init; }

    [JsonPropertyName("pRedTran")]
    public decimal? NavRedemption { get; init; }

    [JsonPropertyName("pSubTran")]
    public decimal? NavSubscription { get; init; }

    [JsonPropertyName("iClose")]
    public int? IClose { get; init; }
}