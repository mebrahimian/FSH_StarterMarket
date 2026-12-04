
using FSH.Modules.MarketIntelligence.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data.Common;
using FSH.Modules.MarketIntelligence.Services.Calculations;

namespace FSH.Modules.MarketIntelligence.Services.Portfolio;

public sealed class PortfolioValuationBackfillService(
    MarketIntelligenceDbContext dbContext,
    PortfolioValuationEligibilityService eligibilityService,
    PortfolioValuationReportCalculatorService calculatorService,
    PortfolioValuationSnapshotService snapshotService,
    CalculationChangeService calculationChangeService,
    ILogger<PortfolioValuationBackfillService> logger)
{

    public async Task<int> RunAsync(
        DateOnly evaluationDate,
        int? companyId = null,
        CancellationToken cancellationToken = default)
    {
        const string startPeriod = "1399/01/01";

        if (companyId.HasValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
                companyId.Value);
        }

        // Eligible companies:
        // At least one monthly portfolio report and one
        // valid parent share price during the past 12 months.
        HashSet<int> eligibleCompanyIds =
            await eligibilityService.GetEligibleCompanyIdsAsync(
                evaluationDate,
                cancellationToken);

        if (companyId.HasValue)
        {
            eligibleCompanyIds.IntersectWith(
                new[] { companyId.Value });
        }

        if (eligibleCompanyIds.Count == 0)
        {
            return 0;
        }

        // Read all report revisions only once.
        var revisions =
            await PortfolioValuationReportSelector
                .GetReportRevisionsAsync(
                    dbContext,
                    cancellationToken);

        var availableRevisions = revisions
            .Where(r =>
                eligibleCompanyIds.Contains(r.CompanyId) &&
                r.PublishDateTime.HasValue &&
                DateOnly.FromDateTime(
                    r.PublishDateTime.Value) <= evaluationDate)
            .ToList();

        int processed = 0;
        List<int> failedCompanyIds = [];

        foreach (var companyGroup in availableRevisions
            .GroupBy(r => r.CompanyId)
            .OrderBy(g => g.Key))
        {
            cancellationToken.ThrowIfCancellationRequested();

            int companyProcessed = 0;

            try
            {
                var strategy = dbContext.Database.CreateExecutionStrategy();

                await strategy.ExecuteAsync(async () =>
                {
                    dbContext.ChangeTracker.Clear();
                    companyProcessed = 0;

                    await using var transaction =
                        await dbContext.Database.BeginTransactionAsync(
                            cancellationToken);
                    await CalculationCompanyLock.AcquireAsync(
                        dbContext,
                        companyGroup.Key,
                        "PortfolioValuation",
                        cancellationToken);

                    var periods = companyGroup
    .GroupBy(r => r.PeriodEndDate)
    .OrderBy(g => g.Key, StringComparer.Ordinal)
    .Select(g => new
    {
        PeriodEndDate = g.Key,
        FirstPublishedAt = g.Min(
            r => r.PublishDateTime!.Value),
        Revisions = g.ToArray()
    })
    .ToList();

                    // Skip reports superseded before publication.

                    periods = periods
                        .Where(current => !periods.Any(later =>
                            string.CompareOrdinal(
                                later.PeriodEndDate,
                                current.PeriodEndDate) > 0 &&
                            later.FirstPublishedAt <= current.FirstPublishedAt))
                        .ToList();

                    // Load existing snapshot periods.

                    List<string> existingPeriods =
                        await dbContext.PortfolioValuationSnapshots
                            .AsNoTracking()
                            .Where(x => x.CompanyId == companyGroup.Key)
                            .Select(x => x.PeriodEndDate)
                            .ToListAsync(cancellationToken);

                    HashSet<string> existingPeriodSet =
                        existingPeriods.ToHashSet(StringComparer.Ordinal);

                    string? latestExistingPeriod = existingPeriods
                        .OrderByDescending(x => x, StringComparer.Ordinal)
                        .FirstOrDefault();

                    for (int i = 0; i < periods.Count; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        var period = periods[i];

                        if (string.CompareOrdinal(
                                period.PeriodEndDate,
                                startPeriod) < 0)
                        {
                            continue;
                        }

                        // Preserve every existing snapshot.

                        if (existingPeriodSet.Contains(period.PeriodEndDate))
                        {
                            continue;
                        }

                        // New periods after the current snapshot belong
                        // to the normal incremental process.

                        if (latestExistingPeriod is not null &&
                            string.CompareOrdinal(
                                period.PeriodEndDate,
                                latestExistingPeriod) > 0)
                        {
                            continue;
                        }

                        DateOnly publishedDate =
                            DateOnly.FromDateTime(period.FirstPublishedAt);

                        DateTime? nextPublicationAt =
                            i + 1 < periods.Count
                                ? periods[i + 1].FirstPublishedAt
                                : null;

                        DateOnly valuationDate = evaluationDate;

                        if (nextPublicationAt.HasValue)
                        {
                            if (nextPublicationAt.Value <= period.FirstPublishedAt)
                            {
                                throw new InvalidOperationException(
                                    $"Invalid publication chronology. " +
                                    $"CompanyId={companyGroup.Key}, " +
                                    $"Period={period.PeriodEndDate}");
                            }

                            DateOnly nextPublicationDate =
                                DateOnly.FromDateTime(nextPublicationAt.Value);

                            valuationDate =
                                nextPublicationDate == publishedDate
                                    ? publishedDate
                                    : nextPublicationDate.AddDays(-1);
                        }
                        else if (latestExistingPeriod is not null)
                        {
                            throw new InvalidOperationException(
                                $"Historical valuation cutoff not found. " +
                                $"CompanyId={companyGroup.Key}, " +
                                $"Period={period.PeriodEndDate}");
                        }

                        if (valuationDate < publishedDate)
                        {
                            throw new InvalidOperationException(
                                $"Invalid historical valuation date. " +
                                $"CompanyId={companyGroup.Key}, " +
                                $"Period={period.PeriodEndDate}");
                        }

                        var report = period.Revisions
                            .Where(r =>
                                DateOnly.FromDateTime(
                                    r.PublishDateTime!.Value) <= valuationDate &&
                                (!nextPublicationAt.HasValue ||
                                 r.PublishDateTime!.Value < nextPublicationAt.Value))
                            .OrderByDescending(r => r.PublishDateTime)
                            .ThenByDescending(r => r.TracingNo)
                            .FirstOrDefault();

                        if (report is null)
                        {
                            throw new InvalidOperationException(
                                $"No valid report revision. " +
                                $"CompanyId={companyGroup.Key}, " +
                                $"Period={period.PeriodEndDate}");
                        }

                        var valuation =
                            await calculatorService.CalculateAsync(
                                companyGroup.Key,
                                period.PeriodEndDate,
                                report.DisclosureId,
                                valuationDate,
                                cancellationToken);

                        if (latestExistingPeriod is not null)
                        {
                            bool inserted =
                                await snapshotService.InsertHistoricalAsync(
                                    companyGroup.Key,
                                    period.PeriodEndDate,
                                    report.DisclosureId,
                                    valuation,
                                    valuationDate,
                                    cancellationToken);

                            if (inserted)
                            {
                                companyProcessed++;
                            }
                        }
                        else
                        {
                            await snapshotService.UpsertAsync(
                                companyGroup.Key,
                                period.PeriodEndDate,
                                report.DisclosureId,
                                valuation,
                                valuationDate,
                                null,
                                cancellationToken);

                            companyProcessed++;
                        }
                    }
                    bool needsPerformanceRefresh = companyProcessed > 0;

                    if (!needsPerformanceRefresh)
                    {
                        needsPerformanceRefresh =
                            await dbContext.PortfolioValuationSnapshots
                                .AsNoTracking()
                                .Where(v => v.CompanyId == companyGroup.Key)
                                .AnyAsync(v =>
                                    !dbContext.PortfolioPerformanceSnapshots
                                        .Any(p =>
                                            p.CompanyId == v.CompanyId &&
                                            p.PeriodEndDate == v.PeriodEndDate),
                                    cancellationToken);
                    }

                    if (needsPerformanceRefresh)
                    {
                        await calculationChangeService.MarkChangedAsync(
                            companyGroup.Key,
                            "PortfolioPerformance",
                            cancellationToken);
                    }
                    await transaction.CommitAsync(cancellationToken);

                });
                processed += companyProcessed;
            }
            catch (InvalidOperationException ex)
            {
                failedCompanyIds.Add(companyGroup.Key);

                if (logger.IsEnabled(LogLevel.Error))
                {
                    logger.LogError(
                        ex,
                        "Portfolio valuation backfill failed. CompanyId={CompanyId}",
                        companyGroup.Key);
                }
                if (companyId.HasValue)
                {
                    throw;
                }
            }
            catch (DbUpdateException ex)
            {
                failedCompanyIds.Add(companyGroup.Key);

                if (logger.IsEnabled(LogLevel.Error))
                {
                    logger.LogError(
                        ex,
                        "Portfolio valuation backfill failed. CompanyId={CompanyId}",
                        companyGroup.Key);
                }
                if (companyId.HasValue)
                {
                    throw;
                }
            }
            catch (DbException ex)
            {
                failedCompanyIds.Add(companyGroup.Key);

                if (logger.IsEnabled(LogLevel.Error))
                {
                    logger.LogError(
                        ex,
                        "Portfolio valuation backfill failed. CompanyId={CompanyId}",
                        companyGroup.Key);
                }
                if (companyId.HasValue)
                {
                    throw;
                }
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            finally
            {
                dbContext.ChangeTracker.Clear();
            }
        }

        return processed;
    }
}
