using FSH.Modules.MarketIntelligence.Contracts.Dtos;
using Mediator;

namespace FSH.Modules.MarketIntelligence.Contracts.v1.Performance;

public sealed record GetPerformanceHistoryQuery(
    string Mode,
    int CompanyId)
    : IQuery<PerformanceHistoryResponse>;

public sealed record PerformanceHistoryResponse
{
    public int CompanyId { get; init; }

    public string? Symbol { get; init; }

    public string? CompanyName { get; init; }

    public bool IsLocked { get; init; }

    public bool HasLatestAccess { get; init; }

    public PerformanceMarketDataDto? MarketData { get; init; }

    public IReadOnlyList<PerformanceSnapshotDto> Items
    { get; init; } = [];
}

public sealed record PerformanceMarketDataDto(
    long? ClosingPrice,
    DateOnly? PriceDate,
    decimal? Eps,
    decimal? Pe,
    decimal? SectorPe,
    DateOnly? ValuationDate,
    decimal? NavRedemption = null,
    decimal? NavSubscription = null,
    DateOnly? NavDate = null,
    TimeOnly? NavTime = null,
    decimal? NavPremiumPercent = null);