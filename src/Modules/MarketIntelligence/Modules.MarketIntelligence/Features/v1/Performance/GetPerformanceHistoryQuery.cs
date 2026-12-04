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

    public IReadOnlyList<PerformanceSnapshotDto> Items
    { get; init; } = [];
}