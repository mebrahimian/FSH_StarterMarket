
using FSH.Modules.MarketIntelligence.Contracts.Dtos;
using Mediator;

namespace FSH.Modules.MarketIntelligence.Contracts.v1.Performance;

public sealed record GetPerformanceSnapshotsQuery(
    string Mode,
    string? Search = null,
    int PageNumber = 1,
    int PageSize = 20,
    string? SortBy = null,
    string? SortDir = null,
    string? IndustryGroupId = null,
    string? IndustryId = null,
    string? PeriodMonth = null)
    : IQuery<PerformanceSnapshotsResponse>;

public sealed record PerformanceSnapshotsResponse
{
    public IReadOnlyCollection<PerformanceCompanyItemDto> Items
        { get; init; } = [];

    public int PageNumber { get; init; }

    public int PageSize { get; init; }

    public long TotalCount { get; init; }

    public int TotalPages { get; init; }

    public bool HasNext => PageNumber < TotalPages;

    public bool HasPrevious => PageNumber > 1;

    public PerformanceAggregateDto? Aggregate { get; init; }
}

public sealed record PerformanceAggregateDto
{
    public string PeriodMonth { get; init; } = string.Empty;

    public int ResultCompanyCount { get; init; }

    public int ValueCompanyCount { get; init; }

    public decimal? CurrentValue { get; init; }

    public PerformanceAggregateMetricDto? MonthlyYoY { get; init; }

    public PerformanceAggregateMetricDto? ThreeMonth { get; init; }

    public PerformanceAggregateMetricDto? SixMonth { get; init; }
}

public sealed record PerformanceAggregateMetricDto(
    decimal? CurrentValue,
    decimal? PreviousValue,
    decimal? GrowthPercent,
    int CompanyCount);