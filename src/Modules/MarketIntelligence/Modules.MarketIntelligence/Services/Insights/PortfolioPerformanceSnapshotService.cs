using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain.Insights;
using Microsoft.EntityFrameworkCore;

namespace FSH.Modules.MarketIntelligence.Services.Insights;

public sealed class PortfolioPerformanceSnapshotService(
    MarketIntelligenceDbContext dbContext,
    PortfolioPerformanceAnalyzer analyzer)
{
    public async Task<int> RefreshCompanyAsync(
        int companyId,
        bool forceRebuild = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);

        // Load source valuation information.

        var sourceRows =
            await dbContext.PortfolioValuationSnapshots
                .AsNoTracking()
                .Where(x => x.CompanyId == companyId)
                .Select(x => new
                {
                    x.PeriodEndDate,
                    x.CurrentPortfolioValue,
                    x.CurrentValuationAsOfDate,
                    x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

        if (sourceRows.Count == 0)
        {
            return 0;
        }

        // Resolve company symbol.

        string? symbol =
            await dbContext.CompanyMaster
                .AsNoTracking()
                .Where(x => x.CompanyId == companyId)
                .Select(x => x.Symbol)
                .SingleOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(symbol))
        {
            throw new InvalidOperationException(
                $"Company symbol not found. CompanyId={companyId}");
        }

        // Load existing performance snapshots.

        List<PortfolioPerformanceSnapshot> existingRows =
            await dbContext.PortfolioPerformanceSnapshots
                .Where(x => x.CompanyId == companyId)
                .ToListAsync(cancellationToken);

        Dictionary<string, PortfolioPerformanceSnapshot> existing =
            existingRows.ToDictionary(
                x => x.PeriodEndDate,
                StringComparer.Ordinal);

        // Detect changed or missing periods.

        int earliestChangedMonth = int.MaxValue;

        var periodMonths =
            new Dictionary<string, int>(
                StringComparer.Ordinal);

        foreach (var source in sourceRows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int? monthIndex =
                PortfolioPerformanceAnalyzer.TryGetMonthIndex(
                    source.PeriodEndDate);

            if (!monthIndex.HasValue)
            {
                throw new InvalidOperationException(
                    $"Invalid portfolio period. " +
                    $"CompanyId={companyId}, " +
                    $"Period={source.PeriodEndDate}");
            }

            periodMonths.Add(
                source.PeriodEndDate,
                monthIndex.Value);

            if (forceRebuild ||
                !existing.TryGetValue(
                    source.PeriodEndDate,
                    out var snapshot) ||
                snapshot.SourceValuationUpdatedAt !=
                    source.UpdatedAt ||
                snapshot.SourceValuationAsOfDate !=
                    source.CurrentValuationAsOfDate ||
                snapshot.CurrentPortfolioValue !=
                    source.CurrentPortfolioValue ||
                !string.Equals(
                    snapshot.Symbol,
                    symbol,
                    StringComparison.Ordinal))
            {
                earliestChangedMonth =
                    Math.Min(
                        earliestChangedMonth,
                        monthIndex.Value);
            }
        }

        // Nothing has changed.

        if (earliestChangedMonth == int.MaxValue)
        {
            return 0;
        }

        // A historical change may affect later periods.

        HashSet<string> affectedPeriods =
            periodMonths
                .Where(x => x.Value >= earliestChangedMonth)
                .Select(x => x.Key)
                .ToHashSet(StringComparer.Ordinal);

        // Calculate affected periods.

        Dictionary<string, PortfolioPerformanceMetrics> results =
            await analyzer.AnalyzeCompanyAsync(
                companyId,
                affectedPeriods,
                cancellationToken);

        if (results.Count != affectedPeriods.Count)
        {
            throw new InvalidOperationException(
                $"Incomplete portfolio performance calculation. " +
                $"CompanyId={companyId}, " +
                $"Expected={affectedPeriods.Count}, " +
                $"Calculated={results.Count}");
        }

        int processed = 0;

        foreach (var result in results.OrderBy(x => x.Key))
        {
            cancellationToken.ThrowIfCancellationRequested();

            string periodEndDate = result.Key;

            PortfolioPerformanceMetrics metrics =
                result.Value;

            if (!existing.TryGetValue(
                    periodEndDate,
                    out var snapshot))
            {
                snapshot =
                    new PortfolioPerformanceSnapshot(
                        companyId,
                        symbol,
                        periodEndDate,
                        metrics);

                dbContext.PortfolioPerformanceSnapshots.Add(
                    snapshot);
            }
            else
            {
                snapshot.Update(
                    symbol,
                    metrics);
            }

            processed++;
        }
        if (forceRebuild)
        {
            var obsoleteSnapshots = existingRows
                .Where(x => !periodMonths.ContainsKey(x.PeriodEndDate))
                .ToList();

            dbContext.PortfolioPerformanceSnapshots
                .RemoveRange(obsoleteSnapshots);
        }
        // Persist all affected periods together.

        await dbContext.SaveChangesAsync(
            cancellationToken);

        return processed;
    }
}