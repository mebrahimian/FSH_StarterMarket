namespace FSH.Modules.MarketIntelligence.Contracts.Dtos;

public sealed record PerformanceSnapshotDto
{
    public int CompanyId { get; init; }

    public string PeriodEndDate { get; init; } = string.Empty;

    public string? FiscalYearEndDate { get; init; }

    // Current month

    public decimal? CurrentValue { get; init; }

    public decimal? PreviousYearValue { get; init; }

    public decimal? MonthlyYoYGrowthPercent { get; init; }

    // Rolling 3M

    public decimal? ThreeMonthGrowthPercent { get; init; }

    public decimal? PreviousYearThreeMonthGrowthPercent { get; init; }

    // Rolling 6M

    public decimal? SixMonthGrowthPercent { get; init; }

    public decimal? PreviousYearSixMonthGrowthPercent { get; init; }

    // Fiscal YTD

    public decimal? YearToDateGrowthPercent { get; init; }

    public decimal? PreviousYearToDateGrowthPercent { get; init; }

    // Sales-specific amounts

    public decimal? RollingThreeMonthAmount { get; init; }

    public decimal? PreviousYearRollingThreeMonthAmount { get; init; }

    public decimal? RollingSixMonthAmount { get; init; }

    public decimal? PreviousYearRollingSixMonthAmount { get; init; }

    public decimal? YearToDateAmount { get; init; }

    public decimal? PreviousYearToDateAmount { get; init; }

    // Historical windows

    public IReadOnlyList<PerformanceHistoryWindowDto>
        HistoryWindows
    { get; init; } = [];

    // Metadata

    public int AvailableHistoryMonths { get; init; }

    public DateOnly? SourceValuationAsOfDate { get; init; }

    public DateTimeOffset CalculatedAt { get; init; }
}

public sealed record PerformanceHistoryWindowDto
{
    public int Months { get; init; }

    public decimal? HistoricalChangePercent { get; init; }

    public decimal? AverageValue { get; init; }

    public decimal? CurrentVsAveragePercent { get; init; }

    public decimal? HighValue { get; init; }

    public string? HighPeriod { get; init; }

    public decimal? CurrentVsHighPercent { get; init; }
}

public sealed record PerformanceCompanyItemDto
{
    public int CompanyId { get; init; }

    public string? Symbol { get; init; }

    public string? CompanyName { get; init; }

    public string? IndustryId { get; init; }

    public string? IndustryGroupId { get; init; }

    public bool IsLocked { get; init; }

    public bool HasLatestAccess { get; init; }

    public PerformanceSnapshotDto? Snapshot { get; init; }
}