
using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Services.Calculations;
using FSH.Modules.MarketIntelligence.Services.Insights;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using System.Data.Common;

namespace FSH.Modules.MarketIntelligence.Services.Portfolio;

public sealed class PortfolioValuationBackfillService(
    MarketIntelligenceDbContext dbContext,
    PortfolioValuationEligibilityService eligibilityService,
    PortfolioValuationReportCalculatorService calculatorService,
    PortfolioValuationSnapshotService snapshotService,
    PortfolioPerformanceSnapshotService performanceSnapshotService,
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
        var fundCompanyIds = await dbContext
            .InvestmentPortfolioPositions
            .AsNoTracking()
            .Where(p =>
                p.SourceType == PortfolioSourceType.FundPortfolio &&
                eligibleCompanyIds.Contains(p.ParentCompanyId))
            .Select(p => p.ParentCompanyId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var multiNavMetadata = await dbContext
            .InvestmentPortfolioReportMetadata
            .AsNoTracking()
            .Where(x =>
                 x.SourceType == PortfolioSourceType.FundPortfolio &&
                 x.MetaTableId > 0 &&
                 x.MetaTableCode > 0 &&
                 fundCompanyIds.Contains((int?)x.MetaTableId ?? 0))
            .Select(x => new
                {
                   x.DisclosureId,
                   x.TracingNo,
                   x.PeriodEndToDate,
                   OwnerId = (int?)x.MetaTableId ?? 0,
                   IssuerId = (int?)x.MetaTableCode ?? 0
                })
            .ToListAsync(cancellationToken);

        var multiNavByTracingNo = multiNavMetadata
            .ToLookup(x => x.TracingNo);

        var fundIssuerIds = fundCompanyIds
            .Concat(multiNavMetadata.Select(x => x.IssuerId))
            .Distinct()
            .ToList();
        var disclosuresByTracingNo =
    await dbContext.Disclosures
        .AsNoTracking()
        .Where(x =>
            (x.Let == 58 &&
                (!x.CompanyId.HasValue ||
                 eligibleCompanyIds.Contains(x.CompanyId.Value)))
            ||
            (x.Let == null &&
             x.CompanyId.HasValue &&
             fundIssuerIds.Contains(x.CompanyId.Value)))
        .Select(x => new
        {
            x.Id,
            x.TracingNo,
            x.PreviousVersionTracingNo,
            x.CompanyId,
            x.PublishDateTime,
            x.Title
        })
        .ToDictionaryAsync(
            x => x.TracingNo,
            cancellationToken);
        if (companyId == 1860)
        {
            Console.WriteLine(
                $"MULTINAV: FundIds={string.Join(",", fundCompanyIds)}");

            Console.WriteLine(
                $"MULTINAV: IssuerIds={string.Join(",", fundIssuerIds)}");

            Console.WriteLine(
                $"MULTINAV: MetadataCount={multiNavMetadata.Count}");

            foreach (var r in availableRevisions)
            {
                bool found = disclosuresByTracingNo.TryGetValue(
                    r.TracingNo, out var d);

                Console.WriteLine(
                    $"MULTINAV: Owner={r.CompanyId}, " +
                    $"TracingNo={r.TracingNo}, " +
                    $"Period=[{r.PeriodEndDate}], " +
                    $"DisclosureFound={found}, " +
                    $"Issuer={d?.CompanyId}, " +
                    $"Published={d?.PublishDateTime}, " +
                    $"Previous={d?.PreviousVersionTracingNo}");

                foreach (var m in multiNavByTracingNo[r.TracingNo])
                {
                    Console.WriteLine(
                        $"MULTINAV: MetadataOwner={m.OwnerId}, " +
                        $"MetadataIssuer={m.IssuerId}, " +
                        $"MetadataPeriod=[{m.PeriodEndToDate}], " +
                        $"IdMatch={m.DisclosureId == d?.Id}, " +
                        $"OwnerMatch={m.OwnerId == r.CompanyId}, " +
                        $"IssuerMatch={m.IssuerId == d?.CompanyId}, " +
                        $"PeriodMatch={m.PeriodEndToDate == r.PeriodEndDate}");
                }
            }
        }
        DateTime? GetFirstPublication(
            PortfolioValuationReportRef report)
        {
            long tracingNo = report.TracingNo;

            HashSet<long> visited = [];

            DateTime? newerPublication = null;
            int? sharedIssuerId = null;
            while (true)
            {
                if (!visited.Add(tracingNo))
                {
                    return null;
                }

                if (!disclosuresByTracingNo.TryGetValue(
                        tracingNo,
                        out var disclosure))
                {
                    return null;
                }

                if (tracingNo == report.TracingNo &&
    disclosure.CompanyId.HasValue &&
    disclosure.CompanyId.Value != report.CompanyId)
                {
                    sharedIssuerId = disclosure.CompanyId.Value;
                }

                if (sharedIssuerId.HasValue)
                {
                    bool validMultiNavOwner =
                        disclosure.CompanyId == sharedIssuerId &&
                        multiNavByTracingNo[tracingNo].Any(x =>
                            x.DisclosureId == disclosure.Id &&
                            x.OwnerId == report.CompanyId &&
                            x.IssuerId == sharedIssuerId.Value &&
                            x.PeriodEndToDate == report.PeriodEndDate);

                    if (!validMultiNavOwner)
                    {
                        return null;
                    }
                }
                else if (disclosure.CompanyId.HasValue &&
                         disclosure.CompanyId.Value != report.CompanyId)
                {
                    return null;
                }

                if (disclosure.PublishDateTime is not DateTime publishedAt)
                {
                    return null;
                }

                if (newerPublication.HasValue &&
                    publishedAt >= newerPublication.Value)
                {
                    return null;
                }

                if (disclosure.PreviousVersionTracingNo
                    is not long previousTracingNo)
                {
                    if (disclosure.Title
                        .Replace('ي', 'ی')
                        .Contains(
                            "اصلاحیه",
                            StringComparison.Ordinal))
                    {
                        return null;
                    }

                    return publishedAt;
                }

                newerPublication = publishedAt;
                tracingNo = previousTracingNo;
            }
        }
        Console.WriteLine(
    $"REBUILD: CompanyId={companyId}, " +
    $"Revisions={availableRevisions.Count}, " +
    $"Disclosures={disclosuresByTracingNo.Count}");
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
                                r => GetFirstPublication(r)),
                            Revisions = g.ToArray()
                        })
                        .ToList();

                    var rebuildPeriods = periods
    .Where(x => string.CompareOrdinal(
        x.PeriodEndDate,
        startPeriod) >= 0)
    .ToList();

                    List<string> existingPeriods =
                        await dbContext.PortfolioValuationSnapshots
                            .AsNoTracking()
                            .Where(x => x.CompanyId == companyGroup.Key)
                            .Select(x => x.PeriodEndDate)
                            .ToListAsync(cancellationToken);

                    HashSet<string> rebuildPeriodSet = rebuildPeriods
                        .Select(x => x.PeriodEndDate)
                        .ToHashSet(StringComparer.Ordinal);

                    if (existingPeriods.Any(x =>
                        !rebuildPeriodSet.Contains(x)))
                    {
                        throw new InvalidOperationException(
                            $"Incomplete report history. " +
                            $"CompanyId={companyGroup.Key}");
                    }

                    PortfolioValuationSnapshot? previousSnapshot = null;

                    for (int i = 0; i < rebuildPeriods.Count; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        var period = rebuildPeriods[i];

                        Console.WriteLine(
                            $"REBUILD PERIOD: {i + 1}/{rebuildPeriods.Count} | " +
                            $"CompanyId={companyGroup.Key} | " +
                            $"Period={period.PeriodEndDate}");

                        bool isHistorical = i + 1 < rebuildPeriods.Count;

                        if (period.FirstPublishedAt is not DateTime firstPublishedAt ||
                            (isHistorical &&
                             !rebuildPeriods[i + 1].FirstPublishedAt.HasValue))
                        {
                            throw new InvalidOperationException(
                                $"Historical publication date unresolved. " +
                                $"CompanyId={companyGroup.Key}, " +
                                $"Period={period.PeriodEndDate}");
                        }

                        DateOnly publishedDate =
                            DateOnly.FromDateTime(firstPublishedAt);

                        DateOnly valuationDate = evaluationDate;

                        if (isHistorical)
                        {
                            DateOnly nextPublicationDate =
                                DateOnly.FromDateTime(
                                    rebuildPeriods[i + 1].FirstPublishedAt!.Value);

                            valuationDate =
                                nextPublicationDate == publishedDate
                                    ? publishedDate
                                    : nextPublicationDate.AddDays(-1);
                        }

                        if (valuationDate < publishedDate ||
                            valuationDate > evaluationDate)
                        {
                            throw new InvalidOperationException(
                                $"Invalid historical valuation date. " +
                                $"CompanyId={companyGroup.Key}, " +
                                $"Period={period.PeriodEndDate}");
                        }

                        var report = period.Revisions
                            .OrderByDescending(r => r.PublishDateTime)
                            .ThenByDescending(r => r.TracingNo)
                            .First();

                        var valuation =
                           await calculatorService.CalculateAsync(
                               companyGroup.Key,
                               period.PeriodEndDate,
                               report.DisclosureId,
                               valuationDate,
                               useCurrentCapital: !isHistorical,
                               cancellationToken: cancellationToken);

                        previousSnapshot =
                            await snapshotService.RebuildPeriodAsync(
                                companyGroup.Key,
                                period.PeriodEndDate,
                                report.DisclosureId,
                                valuation,
                                valuationDate,
                                previousSnapshot,
                                isHistorical,
                                cancellationToken);

                        companyProcessed++;
                    }
                    // Rebuild all portfolio performance snapshots
                    // using the refreshed valuation history.

                    if (companyProcessed > 0)
                    {
                        int performanceProcessed =
                            await performanceSnapshotService.RefreshCompanyAsync(
                                companyGroup.Key,
                                forceRebuild: true,
                                cancellationToken: cancellationToken);

                        if (performanceProcessed != companyProcessed)
                        {
                            throw new InvalidOperationException(
                                $"Incomplete portfolio performance rebuild. " +
                                $"CompanyId={companyGroup.Key}, " +
                                $"Expected={companyProcessed}, " +
                                $"Processed={performanceProcessed}");
                        }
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
