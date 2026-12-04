using FSH.Modules.MarketIntelligence.Contracts.Dtos;
using FSH.Modules.MarketIntelligence.Domain.Insights;

namespace FSH.Modules.MarketIntelligence.Features.v1.Performance;

internal static class PerformanceSnapshotMapper
{
    public static PerformanceSnapshotDto Map(
        PortfolioPerformanceSnapshot x)
    {
        return new PerformanceSnapshotDto
        {
            CompanyId = x.CompanyId,
            PeriodEndDate = x.PeriodEndDate,

            CurrentValue = x.CurrentPortfolioValue,
            PreviousYearValue = x.PreviousYearPortfolioValue,
            MonthlyYoYGrowthPercent =
                x.MonthlyYoYValueGrowthPercent,

            ThreeMonthGrowthPercent =
                x.RollingThreeMonthChangePercent,

            PreviousYearThreeMonthGrowthPercent =
                x.PreviousYearRollingThreeMonthChangePercent,

            SixMonthGrowthPercent =
                x.RollingSixMonthChangePercent,

            PreviousYearSixMonthGrowthPercent =
                x.PreviousYearRollingSixMonthChangePercent,

            YearToDateGrowthPercent =
                x.YearToDateChangePercent,

            PreviousYearToDateGrowthPercent =
                x.PreviousYearToDateChangePercent,

            AvailableHistoryMonths =
                x.AvailableHistoryMonths,

            SourceValuationAsOfDate =
                x.SourceValuationAsOfDate,

            CalculatedAt = x.CalculatedAt,

            HistoryWindows =
            [
                Window(
                    3,
                    x.ThreeMonthChangePercent,
                    null,
                    x.CurrentVsThreeMonthAveragePercent,
                    x.ThreeMonthHigh,
                    x.ThreeMonthHighPeriod,
                    x.CurrentVsThreeMonthHighPercent),

                Window(
                    6,
                    x.SixMonthChangePercent,
                    null,
                    x.CurrentVsSixMonthAveragePercent,
                    x.SixMonthHigh,
                    x.SixMonthHighPeriod,
                    x.CurrentVsSixMonthHighPercent),

                Window(
                    12,
                    x.TwelveMonthChangePercent,
                    null,
                    x.CurrentVsTwelveMonthAveragePercent,
                    x.TwelveMonthHigh,
                    x.TwelveMonthHighPeriod,
                    x.CurrentVsTwelveMonthHighPercent),

                Window(
                    24,
                    x.TwentyFourMonthChangePercent,
                    null,
                    x.CurrentVsTwentyFourMonthAveragePercent,
                    x.TwentyFourMonthHigh,
                    x.TwentyFourMonthHighPeriod,
                    x.CurrentVsTwentyFourMonthHighPercent),

                Window(
                    60,
                    x.SixtyMonthChangePercent,
                    null,
                    x.CurrentVsSixtyMonthAveragePercent,
                    x.SixtyMonthHigh,
                    x.SixtyMonthHighPeriod,
                    x.CurrentVsSixtyMonthHighPercent)
            ]
        };
    }

    public static PerformanceSnapshotDto Map(
        SalesPerformanceSnapshot x)
    {
        return new PerformanceSnapshotDto
        {
            CompanyId = x.CompanyId,
            PeriodEndDate = x.PeriodEndDate,

            CurrentValue = x.CurrentAmount,
            PreviousYearValue = x.PreviousYearCurrentAmount,
            MonthlyYoYGrowthPercent = x.MonthlyYoYGrowthPercent,

            ThreeMonthGrowthPercent =
                x.ThreeMonthYoYGrowthPercent,

            SixMonthGrowthPercent =
                x.SixMonthYoYGrowthPercent,

            YearToDateGrowthPercent =
                x.YearToDateYoYGrowthPercent,

            RollingThreeMonthAmount =
                x.RollingThreeMonthAmount,

            PreviousYearRollingThreeMonthAmount =
                x.PreviousYearRollingThreeMonthAmount,

            RollingSixMonthAmount =
                x.RollingSixMonthAmount,

            PreviousYearRollingSixMonthAmount =
                x.PreviousYearRollingSixMonthAmount,

            YearToDateAmount =
                x.YearToDateAmount,

            PreviousYearToDateAmount =
                x.PreviousYearToDateAmount,

            AvailableHistoryMonths =
                x.AvailableHistoryMonths,

            CalculatedAt = x.CalculatedAt,

            HistoryWindows =
            [
                Window(
                    3,
                    null,
                    x.ThreeMonthAverage,
                    x.CurrentVsThreeMonthAveragePercent,
                    x.ThreeMonthHigh,
                    x.ThreeMonthHighPeriod,
                    x.CurrentVsThreeMonthHighPercent),

                Window(
                    6,
                    null,
                    x.SixMonthAverage,
                    x.CurrentVsSixMonthAveragePercent,
                    x.SixMonthHigh,
                    x.SixMonthHighPeriod,
                    x.CurrentVsSixMonthHighPercent),

                Window(
                    12,
                    null,
                    x.TwelveMonthAverage,
                    x.CurrentVsTwelveMonthAveragePercent,
                    x.TwelveMonthHigh,
                    x.TwelveMonthHighPeriod,
                    x.CurrentVsTwelveMonthHighPercent),

                Window(
                    24,
                    null,
                    x.TwentyFourMonthAverage,
                    x.CurrentVsTwentyFourMonthAveragePercent,
                    x.TwentyFourMonthHigh,
                    x.TwentyFourMonthHighPeriod,
                    x.CurrentVsTwentyFourMonthHighPercent),

                Window(
                    60,
                    null,
                    x.SixtyMonthAverage,
                    x.CurrentVsSixtyMonthAveragePercent,
                    x.SixtyMonthHigh,
                    x.SixtyMonthHighPeriod,
                    x.CurrentVsSixtyMonthHighPercent)
            ]
        };
    }

    private static PerformanceHistoryWindowDto Window(
        int months,
        decimal? historicalChange,
        decimal? average,
        decimal? currentVsAverage,
        decimal? high,
        string? highPeriod,
        decimal? currentVsHigh)
    {
        return new PerformanceHistoryWindowDto
        {
            Months = months,
            HistoricalChangePercent = historicalChange,
            AverageValue = average,
            CurrentVsAveragePercent = currentVsAverage,
            HighValue = high,
            HighPeriod = highPeriod,
            CurrentVsHighPercent = currentVsHigh
        };
    }
}