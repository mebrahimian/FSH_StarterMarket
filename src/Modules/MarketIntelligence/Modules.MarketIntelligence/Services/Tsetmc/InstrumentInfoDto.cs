using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace FSH.Modules.MarketIntelligence.Services.Tsetmc;

[SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instantiated by System.Text.Json during deserialization.")]
internal sealed class InstrumentInfoDto
{
    [JsonPropertyName("insCode")]
    public string InsCode { get; set; } = string.Empty;

    [JsonPropertyName("zTitad")]
    public decimal? ZTitad { get; set; }

    [JsonPropertyName("etfIssuedUnit")]
    public decimal? EtfIssuedUnit { get; set; }

    [JsonPropertyName("etfUnitDeven")]
    public int? EtfUnitDeven { get; set; }

    [JsonPropertyName("flow")]
    public int? Flow { get; set; }

    [JsonPropertyName("flowTitle")]
    public string? FlowTitle { get; set; }

    [JsonPropertyName("cgrValCot")]
    public string? MarketGroupCode { get; set; }

    [JsonPropertyName("cgrValCotTitle")]
    public string? MarketGroupTitle { get; set; }

    [JsonPropertyName("faraDesc")]
    public string? InstrumentDescription { get; set; }

    [JsonPropertyName("sector")]
    public InstrumentInfoSectorDto? Sector { get; set; }

    [JsonPropertyName("eps")]
    public InstrumentInfoEpsDto? Eps { get; set; }
}
[SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instantiated by System.Text.Json during deserialization.")]
internal sealed class InstrumentInfoSectorDto
{
    [JsonPropertyName("cSecVal")]
    public string? SectorCode { get; set; }

    [JsonPropertyName("lSecVal")]
    public string? SectorName { get; set; }
}

public sealed class InstrumentSearchResponseDto
{
    public IReadOnlyCollection<InstrumentSearchItemDto>
        InstrumentSearch
    { get; init; } = [];
}

public sealed class InstrumentSearchItemDto
{
    public string InsCode { get; init; } = string.Empty;

    public string LVal30 { get; init; } = string.Empty;

    public string LVal18AFC { get; init; } = string.Empty;
}

public sealed class InstrumentIdentityResponseDto
{
    public InstrumentIdentityDto? InstrumentIdentity { get; init; }
}

public sealed class InstrumentIdentityDto
{
    public string CIsin { get; init; } = string.Empty;

    public string LVal30 { get; init; } = string.Empty;

    public string LVal18AFC { get; init; } = string.Empty;

    public string YVal { get; init; } = string.Empty;
}
