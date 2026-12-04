using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Insights;
using Microsoft.EntityFrameworkCore;

namespace FSH.Modules.MarketIntelligence.Services.Insights;
public sealed class PortfolioPerformanceAnalyzer(
    MarketIntelligenceDbContext dbContext)
{
    public async Task<Dictionary<string, PortfolioPerformanceMetrics>>
        AnalyzeCompanyAsync(
            int companyId,
            IReadOnlySet<string>? affectedPeriods = null,
            CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);

        var result =
            new Dictionary<string, PortfolioPerformanceMetrics>(
                StringComparer.Ordinal);

        // Load valuation history only once.

        var rows =
            await dbContext.PortfolioValuationSnapshots
                .AsNoTracking()
                .Where(x => x.CompanyId == companyId)
                .Select(x => new
                {
                    x.PeriodEndDate,
                    x.CurrentDisclosureId,
                    x.CurrentPortfolioValue,
                    x.CurrentValuationAsOfDate,
                    x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return result;
        }

        // Fiscal year information.

        var metadataRows =
            await (
                from snapshot in dbContext.PortfolioValuationSnapshots.AsNoTracking()
                join metadata in dbContext.Set<InvestmentPortfolioReportMetadata>()
                    .AsNoTracking()
                    on snapshot.CurrentDisclosureId equals metadata.DisclosureId
                where snapshot.CompanyId == companyId
                select new
                {
                    metadata.DisclosureId,
                    metadata.YearEndToDate
                })
                .Distinct()
                .ToListAsync(cancellationToken);

        var fiscalYears = new Dictionary<Guid, int>();

        foreach (var group in metadataRows.GroupBy(x => x.DisclosureId))
        {
            int[] fiscalMonths = group
                .Select(x => TryGetMonthIndex(x.YearEndToDate))
                .Where(x => x.HasValue)
                .Select(x => x.GetValueOrDefault())
                .Distinct()
                .ToArray();

            if (fiscalMonths.Length == 1)
            {
                fiscalYears.Add(group.Key, fiscalMonths[0]);
            }
        }

        // Build monthly valuation history.

        var points = new List<ValuationPoint>(rows.Count);

        foreach (var row in rows)
        {
            int? monthIndex = TryGetMonthIndex(row.PeriodEndDate);

            if (!monthIndex.HasValue)
            {
                throw new InvalidOperationException(
                    $"Invalid portfolio period. " +
                    $"CompanyId={companyId}, " +
                    $"Period={row.PeriodEndDate}");
            }

            points.Add(new ValuationPoint(
                monthIndex.Value,
                row.PeriodEndDate,
                row.CurrentDisclosureId,
                row.CurrentPortfolioValue,
                row.CurrentValuationAsOfDate,
                row.UpdatedAt));
        }

        // Ambiguous months are not used as historical baselines.

        Dictionary<int, ValuationPoint> history =
            points
                .GroupBy(x => x.MonthIndex)
                .Where(x => x.Count() == 1)
                .ToDictionary(
                    x => x.Key,
                    x => x.First());

        foreach (ValuationPoint current in points)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (affectedPeriods is not null &&
                !affectedPeriods.Contains(current.PeriodEndDate))
            {
                continue;
            }

            result.Add(
                current.PeriodEndDate,
                CalculateMetrics(
                    current,
                    history,
                    fiscalYears));
        }

        return result;
    }

    private static PortfolioPerformanceMetrics CalculateMetrics(
        ValuationPoint current,
        Dictionary<int, ValuationPoint> history,
        Dictionary<Guid, int> fiscalYears)
    {
        int month = current.MonthIndex;
        decimal? currentValue = current.Value;

        decimal? previousYearValue =
            GetValue(history, month - 12);

        // Rolling changes including current month.

        decimal? rollingThreeMonth =
            GetChange(history, month, 3);

        decimal? previousYearRollingThreeMonth =
            GetChange(history, month - 12, 3);

        decimal? rollingSixMonth =
            GetChange(history, month, 6);

        decimal? previousYearRollingSixMonth =
            GetChange(history, month - 12, 6);

        // Historical baselines excluding current month.

        WindowResult? previousThreeMonths =
            GetWindow(history, month - 1, 3);

        WindowResult? previousSixMonths =
            GetWindow(history, month - 1, 6);

        WindowResult? previousTwelveMonths =
            GetWindow(history, month - 1, 12);

        WindowResult? previousTwentyFourMonths =
            GetWindow(history, month - 1, 24);

        WindowResult? previousSixtyMonths =
            GetWindow(history, month - 1, 60);

        // Fiscal YTD.

        int? currentFiscalEnd =
            GetFiscalEnd(current, fiscalYears);

        ValuationPoint? previousYearPoint =
            history.GetValueOrDefault(month - 12);

        int? previousFiscalEnd =
            GetFiscalEnd(previousYearPoint, fiscalYears);

        decimal? yearToDate =
            GetFiscalChange(
                history,
                month,
                currentFiscalEnd);

        decimal? previousYearToDate =
            GetFiscalChange(
                history,
                month - 12,
                previousFiscalEnd);

        decimal? yearToDateDifference = null;

        if (currentFiscalEnd.HasValue &&
            previousFiscalEnd.HasValue &&
            currentFiscalEnd.Value - previousFiscalEnd.Value == 12)
        {
            yearToDateDifference =
                yearToDate - previousYearToDate;
        }

        return new PortfolioPerformanceMetrics
        {
            // Current month / YoY

            CurrentPortfolioValue =
                currentValue,

            PreviousYearPortfolioValue =
                previousYearValue,

            MonthlyYoYValueGrowthPercent =
                GrowthPercent(currentValue, previousYearValue),

            // Rolling 3M

            RollingThreeMonthChangePercent =
                rollingThreeMonth,

            PreviousYearRollingThreeMonthChangePercent =
                previousYearRollingThreeMonth,

            ThreeMonthYoYGrowthDifference =
                rollingThreeMonth - previousYearRollingThreeMonth,

            // Rolling 6M

            RollingSixMonthChangePercent =
                rollingSixMonth,

            PreviousYearRollingSixMonthChangePercent =
                previousYearRollingSixMonth,

            SixMonthYoYGrowthDifference =
                rollingSixMonth - previousYearRollingSixMonth,

            // Fiscal YTD

            YearToDateChangePercent =
                yearToDate,

            PreviousYearToDateChangePercent =
                previousYearToDate,

            YearToDateYoYGrowthDifference =
                yearToDateDifference,

            // Historical changes excluding current month

            ThreeMonthChangePercent =
                GetChange(history, month - 1, 3),

            SixMonthChangePercent =
                GetChange(history, month - 1, 6),

            TwelveMonthChangePercent =
                GetChange(history, month - 1, 12),

            TwentyFourMonthChangePercent =
                GetChange(history, month - 1, 24),

            SixtyMonthChangePercent =
                GetChange(history, month - 1, 60),

            // Current vs historical averages

            CurrentVsThreeMonthAveragePercent =
                GrowthPercent(
                    currentValue,
                    previousThreeMonths?.Average),

            CurrentVsSixMonthAveragePercent =
                GrowthPercent(
                    currentValue,
                    previousSixMonths?.Average),

            CurrentVsTwelveMonthAveragePercent =
                GrowthPercent(
                    currentValue,
                    previousTwelveMonths?.Average),

            CurrentVsTwentyFourMonthAveragePercent =
                GrowthPercent(
                    currentValue,
                    previousTwentyFourMonths?.Average),

            CurrentVsSixtyMonthAveragePercent =
                GrowthPercent(
                    currentValue,
                    previousSixtyMonths?.Average),

            // Historical highs

            ThreeMonthHigh =
                previousThreeMonths?.HighValue,

            ThreeMonthHighPeriod =
                previousThreeMonths?.HighPeriod,

            SixMonthHigh =
                previousSixMonths?.HighValue,

            SixMonthHighPeriod =
                previousSixMonths?.HighPeriod,

            TwelveMonthHigh =
                previousTwelveMonths?.HighValue,

            TwelveMonthHighPeriod =
                previousTwelveMonths?.HighPeriod,

            TwentyFourMonthHigh =
                previousTwentyFourMonths?.HighValue,

            TwentyFourMonthHighPeriod =
                previousTwentyFourMonths?.HighPeriod,

            SixtyMonthHigh =
                previousSixtyMonths?.HighValue,

            SixtyMonthHighPeriod =
                previousSixtyMonths?.HighPeriod,

            // Current vs historical highs

            CurrentVsThreeMonthHighPercent =
                GrowthPercent(
                    currentValue,
                    previousThreeMonths?.HighValue),

            CurrentVsSixMonthHighPercent =
                GrowthPercent(
                    currentValue,
                    previousSixMonths?.HighValue),

            CurrentVsTwelveMonthHighPercent =
                GrowthPercent(
                    currentValue,
                    previousTwelveMonths?.HighValue),

            CurrentVsTwentyFourMonthHighPercent =
                GrowthPercent(
                    currentValue,
                    previousTwentyFourMonths?.HighValue),

            CurrentVsSixtyMonthHighPercent =
                GrowthPercent(
                    currentValue,
                    previousSixtyMonths?.HighValue),

            // Source metadata

            SourceValuationAsOfDate =
                current.ValuationAsOfDate,

            SourceValuationUpdatedAt =
                current.UpdatedAt,

            // History quality

            AvailableHistoryMonths =
                CountAvailableHistoryMonths(history, month)
        };
    }

    private static decimal? GetValue(
        Dictionary<int, ValuationPoint> history,
        int monthIndex)
    {
        return history.TryGetValue(monthIndex, out var point)
            ? point.Value
            : null;
    }

    private static decimal? GetChange(
        Dictionary<int, ValuationPoint> history,
        int endMonth,
        int monthCount)
    {
        // N-month change requires N+1 consecutive values.

        for (int offset = 0; offset <= monthCount; offset++)
        {
            if (!GetValue(history, endMonth - offset).HasValue)
            {
                return null;
            }
        }

        return GrowthPercent(
            GetValue(history, endMonth),
            GetValue(history, endMonth - monthCount));
    }
    private static WindowResult? GetWindow(
        Dictionary<int, ValuationPoint> history,
        int endMonth,
        int monthCount)
    {
        var values = new List<ValuationPoint>(monthCount);

        for (int offset = 0; offset < monthCount; offset++)
        {
            if (!history.TryGetValue(
                    endMonth - offset,
                    out var point) ||
                !point.Value.HasValue)
            {
                return null;
            }

            values.Add(point);
        }

        decimal average =
            values.Average(x => x.Value!.Value);

        ValuationPoint high =
            values
                .OrderByDescending(x => x.Value)
                .ThenByDescending(x => x.MonthIndex)
                .First();

        return new WindowResult(
            average,
            high.Value!.Value,
            high.PeriodEndDate);
    }
    private static decimal? GrowthPercent(
        decimal? current,
        decimal? baseline)
    {
        if (!current.HasValue ||
            !baseline.HasValue ||
            baseline.Value <= 0m)
        {
            return null;
        }

        return Math.Round(
            ((current.Value - baseline.Value) /
                baseline.Value) * 100m,
            2);
    }

    private static int? GetFiscalEnd(
        ValuationPoint? point,
        Dictionary<Guid, int> fiscalYears)
    {
        if (point is null ||
            !fiscalYears.TryGetValue(
                point.DisclosureId,
                out int fiscalEnd))
        {
            return null;
        }

        int remainingMonths =
            fiscalEnd - point.MonthIndex;

        if (remainingMonths is < 0 or > 11)
        {
            return null;
        }

        return fiscalEnd;
    }
    private static decimal? GetFiscalChange(
        Dictionary<int, ValuationPoint> history,
        int currentMonth,
        int? fiscalEnd)
    {
        if (!fiscalEnd.HasValue)
        {
            return null;
        }

        int previousFiscalEnd =
            fiscalEnd.Value - 12;

        int elapsedMonths =
            currentMonth - previousFiscalEnd;

        if (elapsedMonths is < 1 or > 12)
        {
            return null;
        }

        return GetChange(
            history,
            currentMonth,
            elapsedMonths);
    }
    private static int CountAvailableHistoryMonths(
        Dictionary<int, ValuationPoint> history,
        int currentMonth)
    {
        int count = 0;

        for (int offset = 1; offset <= 60; offset++)
        {
            if (!GetValue(
                    history,
                    currentMonth - offset).HasValue)
            {
                break;
            }

            count++;
        }

        return count;
    }
    internal static int? TryGetMonthIndex(string? period)
    {
        if (string.IsNullOrWhiteSpace(period))
        {
            return null;
        }

        period = period.Trim();

        if (period.Length < 7 ||
            period[4] != '/')
        {
            return null;
        }

        int year = ReadDigits(period.AsSpan(0, 4));
        int month = ReadDigits(period.AsSpan(5, 2));

        if (year <= 0 ||
            month is < 1 or > 12)
        {
            return null;
        }
        return (year * 12) + month - 1;
    }

    private static int ReadDigits(ReadOnlySpan<char> characters)
    {
        int result = 0;
        foreach (char character in characters)
        {
            int digit;
            if (character is >= '0' and <= '9')
            {
                digit = character - '0';
            }
            else if (character is >= '۰' and <= '۹')
            {
                digit = character - '۰';
            }
            else if (character is >= '٠' and <= '٩')
            {
                digit = character - '٠';
            }
            else
            {
                return -1;
            }
            result = (result * 10) + digit;
        }
        return result;
    }
    private sealed record ValuationPoint(
        int MonthIndex,
        string PeriodEndDate,
        Guid DisclosureId,
        decimal? Value,
        DateOnly? ValuationAsOfDate,
        DateTimeOffset UpdatedAt);
    private sealed record WindowResult(
        decimal Average,
        decimal HighValue,
        string HighPeriod);
}