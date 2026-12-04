using FSH.Framework.Core.Domain;

namespace FSH.Modules.MarketIntelligence.Domain.Insights;

public sealed class PortfolioPerformanceSnapshot
    : BaseEntity<Guid>, IGlobalEntity
{
    private PortfolioPerformanceSnapshot()
    {
    }

    public PortfolioPerformanceSnapshot(
        int companyId,
        string symbol,
        string periodEndDate,
        PortfolioPerformanceMetrics metrics)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentException.ThrowIfNullOrWhiteSpace(periodEndDate);
        ArgumentNullException.ThrowIfNull(metrics);

        CompanyId = companyId;
        Symbol = symbol;
        PeriodEndDate = periodEndDate;

        Apply(metrics);
    }

    public int CompanyId { get; private set; }
    public string Symbol { get; private set; } = string.Empty;
    public string PeriodEndDate { get; private set; } = string.Empty;

    // Current month / 1M

    public decimal? CurrentPortfolioValue { get; private set; }
    public decimal? PreviousYearPortfolioValue { get; private set; }
    public decimal? MonthlyYoYValueGrowthPercent { get; private set; }

    // Rolling 3M

    public decimal? RollingThreeMonthChangePercent { get; private set; }
    public decimal? PreviousYearRollingThreeMonthChangePercent { get; private set; }
    public decimal? ThreeMonthYoYGrowthDifference { get; private set; }

    // Rolling 6M

    public decimal? RollingSixMonthChangePercent { get; private set; }
    public decimal? PreviousYearRollingSixMonthChangePercent { get; private set; }
    public decimal? SixMonthYoYGrowthDifference { get; private set; }

    // Fiscal YTD

    public decimal? YearToDateChangePercent { get; private set; }
    public decimal? PreviousYearToDateChangePercent { get; private set; }
    public decimal? YearToDateYoYGrowthDifference { get; private set; }

    // Historical changes
    // Excluding current month

    public decimal? ThreeMonthChangePercent { get; private set; }
    public decimal? SixMonthChangePercent { get; private set; }
    public decimal? TwelveMonthChangePercent { get; private set; }
    public decimal? TwentyFourMonthChangePercent { get; private set; }
    public decimal? SixtyMonthChangePercent { get; private set; }

    // Distance from historical average values

    public decimal? CurrentVsThreeMonthAveragePercent { get; private set; }
    public decimal? CurrentVsSixMonthAveragePercent { get; private set; }
    public decimal? CurrentVsTwelveMonthAveragePercent { get; private set; }
    public decimal? CurrentVsTwentyFourMonthAveragePercent { get; private set; }
    public decimal? CurrentVsSixtyMonthAveragePercent { get; private set; }

    // Historical highs
    // Excluding current month

    public decimal? ThreeMonthHigh { get; private set; }
    public string? ThreeMonthHighPeriod { get; private set; }

    public decimal? SixMonthHigh { get; private set; }
    public string? SixMonthHighPeriod { get; private set; }

    public decimal? TwelveMonthHigh { get; private set; }
    public string? TwelveMonthHighPeriod { get; private set; }

    public decimal? TwentyFourMonthHigh { get; private set; }
    public string? TwentyFourMonthHighPeriod { get; private set; }

    public decimal? SixtyMonthHigh { get; private set; }
    public string? SixtyMonthHighPeriod { get; private set; }

    // Distance from historical highs

    public decimal? CurrentVsThreeMonthHighPercent { get; private set; }
    public decimal? CurrentVsSixMonthHighPercent { get; private set; }
    public decimal? CurrentVsTwelveMonthHighPercent { get; private set; }
    public decimal? CurrentVsTwentyFourMonthHighPercent { get; private set; }
    public decimal? CurrentVsSixtyMonthHighPercent { get; private set; }

    // Source metadata

    public DateOnly? SourceValuationAsOfDate { get; private set; }
    public DateTimeOffset SourceValuationUpdatedAt { get; private set; }

    // History quality

    public int AvailableHistoryMonths { get; private set; }
    public DateTimeOffset CalculatedAt { get; private set; }

    public void Update(
        string symbol,
        PortfolioPerformanceMetrics metrics)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentNullException.ThrowIfNull(metrics);

        Symbol = symbol;

        Apply(metrics);
    }

    private void Apply(PortfolioPerformanceMetrics metrics)
    {
        CurrentPortfolioValue = metrics.CurrentPortfolioValue;
        PreviousYearPortfolioValue = metrics.PreviousYearPortfolioValue;
        MonthlyYoYValueGrowthPercent = metrics.MonthlyYoYValueGrowthPercent;

        RollingThreeMonthChangePercent = metrics.RollingThreeMonthChangePercent;
        PreviousYearRollingThreeMonthChangePercent = metrics.PreviousYearRollingThreeMonthChangePercent;
        ThreeMonthYoYGrowthDifference = metrics.ThreeMonthYoYGrowthDifference;

        RollingSixMonthChangePercent = metrics.RollingSixMonthChangePercent;
        PreviousYearRollingSixMonthChangePercent = metrics.PreviousYearRollingSixMonthChangePercent;
        SixMonthYoYGrowthDifference = metrics.SixMonthYoYGrowthDifference;

        YearToDateChangePercent = metrics.YearToDateChangePercent;
        PreviousYearToDateChangePercent = metrics.PreviousYearToDateChangePercent;
        YearToDateYoYGrowthDifference = metrics.YearToDateYoYGrowthDifference;

        ThreeMonthChangePercent = metrics.ThreeMonthChangePercent;
        SixMonthChangePercent = metrics.SixMonthChangePercent;
        TwelveMonthChangePercent = metrics.TwelveMonthChangePercent;
        TwentyFourMonthChangePercent = metrics.TwentyFourMonthChangePercent;
        SixtyMonthChangePercent = metrics.SixtyMonthChangePercent;

        CurrentVsThreeMonthAveragePercent = metrics.CurrentVsThreeMonthAveragePercent;
        CurrentVsSixMonthAveragePercent = metrics.CurrentVsSixMonthAveragePercent;
        CurrentVsTwelveMonthAveragePercent = metrics.CurrentVsTwelveMonthAveragePercent;
        CurrentVsTwentyFourMonthAveragePercent = metrics.CurrentVsTwentyFourMonthAveragePercent;
        CurrentVsSixtyMonthAveragePercent = metrics.CurrentVsSixtyMonthAveragePercent;

        ThreeMonthHigh = metrics.ThreeMonthHigh;
        ThreeMonthHighPeriod = metrics.ThreeMonthHighPeriod;

        SixMonthHigh = metrics.SixMonthHigh;
        SixMonthHighPeriod = metrics.SixMonthHighPeriod;

        TwelveMonthHigh = metrics.TwelveMonthHigh;
        TwelveMonthHighPeriod = metrics.TwelveMonthHighPeriod;

        TwentyFourMonthHigh = metrics.TwentyFourMonthHigh;
        TwentyFourMonthHighPeriod = metrics.TwentyFourMonthHighPeriod;

        SixtyMonthHigh = metrics.SixtyMonthHigh;
        SixtyMonthHighPeriod = metrics.SixtyMonthHighPeriod;

        CurrentVsThreeMonthHighPercent = metrics.CurrentVsThreeMonthHighPercent;
        CurrentVsSixMonthHighPercent = metrics.CurrentVsSixMonthHighPercent;
        CurrentVsTwelveMonthHighPercent = metrics.CurrentVsTwelveMonthHighPercent;
        CurrentVsTwentyFourMonthHighPercent = metrics.CurrentVsTwentyFourMonthHighPercent;
        CurrentVsSixtyMonthHighPercent = metrics.CurrentVsSixtyMonthHighPercent;

        SourceValuationAsOfDate = metrics.SourceValuationAsOfDate;
        SourceValuationUpdatedAt = metrics.SourceValuationUpdatedAt;

        AvailableHistoryMonths = metrics.AvailableHistoryMonths;
        CalculatedAt = DateTimeOffset.UtcNow;
    }
}

public sealed record PortfolioPerformanceMetrics
{
    public decimal? CurrentPortfolioValue { get; init; }
    public decimal? PreviousYearPortfolioValue { get; init; }
    public decimal? MonthlyYoYValueGrowthPercent { get; init; }

    public decimal? RollingThreeMonthChangePercent { get; init; }
    public decimal? PreviousYearRollingThreeMonthChangePercent { get; init; }
    public decimal? ThreeMonthYoYGrowthDifference { get; init; }

    public decimal? RollingSixMonthChangePercent { get; init; }
    public decimal? PreviousYearRollingSixMonthChangePercent { get; init; }
    public decimal? SixMonthYoYGrowthDifference { get; init; }

    public decimal? YearToDateChangePercent { get; init; }
    public decimal? PreviousYearToDateChangePercent { get; init; }
    public decimal? YearToDateYoYGrowthDifference { get; init; }

    public decimal? ThreeMonthChangePercent { get; init; }
    public decimal? SixMonthChangePercent { get; init; }
    public decimal? TwelveMonthChangePercent { get; init; }
    public decimal? TwentyFourMonthChangePercent { get; init; }
    public decimal? SixtyMonthChangePercent { get; init; }

    public decimal? CurrentVsThreeMonthAveragePercent { get; init; }
    public decimal? CurrentVsSixMonthAveragePercent { get; init; }
    public decimal? CurrentVsTwelveMonthAveragePercent { get; init; }
    public decimal? CurrentVsTwentyFourMonthAveragePercent { get; init; }
    public decimal? CurrentVsSixtyMonthAveragePercent { get; init; }

    public decimal? ThreeMonthHigh { get; init; }
    public string? ThreeMonthHighPeriod { get; init; }

    public decimal? SixMonthHigh { get; init; }
    public string? SixMonthHighPeriod { get; init; }

    public decimal? TwelveMonthHigh { get; init; }
    public string? TwelveMonthHighPeriod { get; init; }

    public decimal? TwentyFourMonthHigh { get; init; }
    public string? TwentyFourMonthHighPeriod { get; init; }

    public decimal? SixtyMonthHigh { get; init; }
    public string? SixtyMonthHighPeriod { get; init; }

    public decimal? CurrentVsThreeMonthHighPercent { get; init; }
    public decimal? CurrentVsSixMonthHighPercent { get; init; }
    public decimal? CurrentVsTwelveMonthHighPercent { get; init; }
    public decimal? CurrentVsTwentyFourMonthHighPercent { get; init; }
    public decimal? CurrentVsSixtyMonthHighPercent { get; init; }

    public DateOnly? SourceValuationAsOfDate { get; init; }
    public DateTimeOffset SourceValuationUpdatedAt { get; init; }

    public int AvailableHistoryMonths { get; init; }
}