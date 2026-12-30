using FSH.Modules.MarketIntelligence.Contracts.v1.PortfolioViewer;
using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using FSH.Modules.MarketIntelligence.Features.v1.PortfolioViewer;
using FSH.Modules.MarketIntelligence.Features.v1.UserSubscriptions;
using FSH.Modules.MarketIntelligence.Services.Calculations;
using FSH.Modules.MarketIntelligence.Services.MarketData;
using FSH.Modules.MarketIntelligence.Services.Portfolio;
using Mediator;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;



namespace Modules.MarketIntelligence.Features.v1.PortfolioViewer;

public sealed class GetPortfolioByDisclosureIdQueryHandler(
    MarketIntelligenceDbContext dbContext,
    DailyPriceMarketPriceProvider marketPriceProvider,
    PortfolioValuationSnapshotService snapshotService,
    CalculationChangeService calculationChangeService,
    IMediator mediator,
    ILogger<GetPortfolioByDisclosureIdQueryHandler> logger) : IQueryHandler<
        GetPortfolioByDisclosureIdQuery,
        PortfolioReportDto?>
{
    public async ValueTask<PortfolioReportDto?> Handle(
        GetPortfolioByDisclosureIdQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
    "PortfolioViewer Database={Database}, DisclosureId={DisclosureId}",
    dbContext.Database.GetDbConnection().Database,
    query.DisclosureId);
        }
        var positions =
            await dbContext.InvestmentPortfolioPositions
                .AsNoTracking()
                .Where(position =>
                    position.DisclosureId == query.DisclosureId)
                .OrderBy(position =>
                    position.RowSequence)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        if (query.CompanyId.HasValue)
        {
            positions = positions
                .Where(x => x.ParentCompanyId == query.CompanyId.Value)
                .ToList();

            if (positions.Count == 0)
            {
                return null;
            }
        }
        else if (positions.Count > 0)
        {
            int[] ownerIds = positions
                .Select(x => x.ParentCompanyId)
                .Distinct()
                .ToArray();

            if (ownerIds.Length > 1)
            {
                int? publisherCompanyId = await dbContext.Disclosures
                    .AsNoTracking()
                    .Where(x => x.Id == query.DisclosureId)
                    .Select(x => x.CompanyId)
                    .FirstOrDefaultAsync(cancellationToken);

                if (!publisherCompanyId.HasValue ||
                    !ownerIds.Contains(publisherCompanyId.Value))
                {
                    return null;
                }

                positions = positions
                    .Where(x =>
                        x.ParentCompanyId == publisherCompanyId.Value)
                    .ToList();
            }
        }
        if (positions.Count == 0)
        {
            // The requested disclosure may have been superseded
            // by a newer revision. Resolve its parent company.

            int? requestedCompanyId = await dbContext.Disclosures
                .AsNoTracking()
                .Where(disclosure =>
                    disclosure.Id == query.DisclosureId)
                .Select(disclosure => disclosure.CompanyId)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            if (!requestedCompanyId.HasValue)
            {
                return null;
            }

            // Find the latest available portfolio for the company,
            // regardless of the originally requested disclosure.

            Guid? latestDisclosureId =
                await dbContext.InvestmentPortfolioPositions
                    .AsNoTracking()
                    .Where(position =>
                        position.ParentCompanyId == requestedCompanyId.Value)
                    .OrderByDescending(position =>
                        position.PeriodEndDate)
                    .ThenByDescending(position =>
                        position.PublishDateTime)
                    .ThenByDescending(position =>
                        position.TracingNo)
                    .Select(position =>
                        (Guid?)position.DisclosureId)
                    .FirstOrDefaultAsync(cancellationToken)
                    .ConfigureAwait(false);

            if (!latestDisclosureId.HasValue)
            {
                return null;
            }

            return await Handle(
                new GetPortfolioByDisclosureIdQuery(
                    latestDisclosureId.Value,
                    OpenLatestForCompany: false,
                    CompanyId: requestedCompanyId.Value),
                cancellationToken);
        }
        logger.LogInformation("Portfolio handler started");
        var firstPosition = positions[0];

        int parentCompanyId = firstPosition.ParentCompanyId;
        string periodEndDate = firstPosition.PeriodEndDate;
        var sourceType = firstPosition.SourceType;

        if (sourceType == PortfolioSourceType.FundPortfolio)
        {
            var selections = await mediator.Send(
                new GetMySubscriptionSelectionsQuery(),
                cancellationToken);

            if (selections.PlanKey != "premium")
            {
                throw new FundPortfolioAccessDeniedException();
            }
        }

        var auditStatus = firstPosition.AuditStatus;
        var liveSourceType = sourceType == PortfolioSourceType.FundPortfolio
            ? PortfolioSourceType.FundPortfolio
            : PortfolioSourceType.MonthlyActivity;

        var navigationReports = await dbContext.InvestmentPortfolioPositions
               .AsNoTracking()
               .Where(position => position.ParentCompanyId == parentCompanyId)
               .Select(position => new
                 {
                    position.DisclosureId,
                    position.PeriodEndDate,
                    position.PublishDateTime,
                     position.TracingNo,
                    position.SourceType,
                    position.AuditStatus,
                 })
               .Distinct()
               .ToListAsync(cancellationToken)
               .ConfigureAwait(false);

        DateOnly evaluationDate = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
                DateTimeOffset.UtcNow,
                "Iran Standard Time").DateTime);

        var latestReport = navigationReports
            .Where(report =>
                report.SourceType == liveSourceType &&
                report.PublishDateTime.HasValue &&
                DateOnly.FromDateTime(
                    report.PublishDateTime.Value) <= evaluationDate)
            .OrderByDescending(report => report.PeriodEndDate, StringComparer.Ordinal)
            .ThenByDescending(report => report.PublishDateTime)
            .ThenByDescending(report => report.TracingNo)
            .FirstOrDefault();

        if (query.OpenLatestForCompany &&
                  latestReport is not null &&
                  latestReport.DisclosureId != query.DisclosureId)
        {
            return await Handle(
                new GetPortfolioByDisclosureIdQuery(
                    latestReport.DisclosureId,
                    OpenLatestForCompany: false,
                    CompanyId: parentCompanyId),
                cancellationToken);
        }
        bool isLatestPortfolio = latestReport is not null &&
                                 latestReport.DisclosureId == query.DisclosureId;
        IReadOnlyList<RelatedPortfolioDto> relatedPortfolios = [];

        if (sourceType == PortfolioSourceType.FundPortfolio)
        {
            int? relatedPublisherId = await dbContext.Disclosures
                .AsNoTracking()
                .Where(x => x.Id == query.DisclosureId)
                .Select(x => x.CompanyId)
                .FirstOrDefaultAsync(cancellationToken);

            if (relatedPublisherId.HasValue)
            {
                var relatedOwners = await dbContext.CompanyMaster
                    .AsNoTracking()
                    .Where(company =>
                        dbContext.InvestmentPortfolioReportMetadata
                            .Any(metadata =>
                                metadata.DisclosureId == query.DisclosureId &&
                                metadata.SourceType == sourceType &&
                                metadata.MetaTableId == company.CompanyId &&
                                metadata.MetaTableCode == relatedPublisherId.Value) &&
                        dbContext.InvestmentPortfolioPositions
                            .Any(position =>
                                position.DisclosureId == query.DisclosureId &&
                                position.SourceType == sourceType &&
                                position.PeriodEndDate == periodEndDate &&
                                position.ParentCompanyId == company.CompanyId))
                    .OrderBy(company =>
                        company.CompanyId == relatedPublisherId.Value ? 0 : 1)
                    .ThenBy(company => company.Symbol)
                    .Select(company => new RelatedPortfolioDto(
                        company.CompanyId,
                        company.Symbol ?? string.Empty,
                        company.CompanyName))
                    .ToListAsync(cancellationToken);

                if (relatedOwners.Count > 1 &&
                    relatedOwners.Any(x => x.CompanyId == parentCompanyId))
                {
                    relatedPortfolios = relatedOwners;
                }
            }
        }
        var strategy = dbContext.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = isLatestPortfolio
                ? await dbContext.Database.BeginTransactionAsync(
                    cancellationToken)
                : null;

            if (isLatestPortfolio)
            {
                dbContext.ChangeTracker.Clear();

                await CalculationCompanyLock.AcquireAsync(
                    dbContext,
                    parentCompanyId,
                    "PortfolioValuation",
                    cancellationToken);

                positions = await dbContext.InvestmentPortfolioPositions
                    .AsNoTracking()
                    .Where(p =>
                        p.DisclosureId == query.DisclosureId &&
                        p.ParentCompanyId == parentCompanyId &&
                        p.PeriodEndDate == periodEndDate &&
                        p.SourceType == liveSourceType)
                    .OrderBy(p => p.RowSequence)
                    .ToListAsync(cancellationToken);

                if (positions.Count == 0)
                {
                    return (PortfolioReportDto?)null;
                }
            }

            decimal? registeredCapital;
            long? currentShareOrUnitCount = null;

            if (isLatestPortfolio)
            {
                bool useIssuedUnitsForValuation = positions.Any(p =>
                    p.SourceType == PortfolioSourceType.FundPortfolio);

                currentShareOrUnitCount = await dbContext.Database
                    .SqlQuery<long?>($"""
                        SELECT CASE
                            WHEN {useIssuedUnitsForValuation} = 1
                                THEN EtfIssuedUnits
                            ELSE TotalShares
                        END AS [Value]
                        FROM marketintelligence.CompanyProfileView
                        WHERE CompanyId = {parentCompanyId}
                        """)
                    .FirstOrDefaultAsync(cancellationToken);

                registeredCapital = await dbContext.Database
                    .SqlQuery<decimal?>($"""
                         SELECT RegisteredCapitalMillionRial AS [Value]
                         FROM marketintelligence.CompanyProfileView
                         WHERE CompanyId = {parentCompanyId}
                         """)
                    .FirstOrDefaultAsync(cancellationToken);
            }
            else
            {
                var metadataQuery = dbContext
                    .InvestmentPortfolioReportMetadata
                    .AsNoTracking()
                    .Where(x =>
                        x.DisclosureId == query.DisclosureId);

                if (sourceType == PortfolioSourceType.FundPortfolio)
                {
                    metadataQuery = metadataQuery
                        .Where(x => x.SourceType == sourceType);

                    int? historicalPublisherId = await dbContext.Disclosures
                        .AsNoTracking()
                        .Where(x => x.Id == query.DisclosureId)
                        .Select(x => x.CompanyId)
                        .FirstOrDefaultAsync(cancellationToken);

                    bool hasOwnerMetadata = await metadataQuery
                        .AnyAsync(x =>
                            x.MetaTableId > 0 &&
                            x.MetaTableCode > 0,
                            cancellationToken);

                    if (hasOwnerMetadata)
                    {
                        metadataQuery = metadataQuery.Where(x =>
                            x.MetaTableId == parentCompanyId &&
                            x.MetaTableCode == historicalPublisherId);
                    }
                    else
                    {
                        metadataQuery = metadataQuery.Where(x =>
                            x.MetaTableId == 0 &&
                            x.MetaTableCode == 0 &&
                            historicalPublisherId == parentCompanyId);
                    }
                }

                registeredCapital = await metadataQuery
                    .Where(x => x.RegisteredCapital.HasValue)
                    .Select(x => x.RegisteredCapital)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            logger.LogInformation("Portfolio handler started");
        var orderedReports = navigationReports
              .Where(report => report.SourceType == sourceType &&
                               report.AuditStatus == auditStatus)
              .OrderBy(report => report.PeriodEndDate, StringComparer.Ordinal)
              .ToList();

        int currentIndex = orderedReports.FindIndex(report => report.DisclosureId == query.DisclosureId);

        Guid? previousDisclosureId = currentIndex > 0
                       ? orderedReports[currentIndex - 1]
                            .DisclosureId
                       : null;

        Guid? nextDisclosureId = currentIndex >= 0 &&
                      currentIndex < orderedReports.Count - 1
                        ? orderedReports[currentIndex + 1]
                             .DisclosureId
                        : null;
        var navigationTargets = navigationReports
                .GroupBy(report => new
                    {
                       report.SourceType,
                       report.AuditStatus,
                    })
                .Select(group =>
        {
            var reports =
                group
                    .OrderBy(
                        report => report.PeriodEndDate,
                        StringComparer.Ordinal)
                    .ToList();

            var target = reports.Find(report => report.PeriodEndDate == periodEndDate)
                       ?? reports.FindLast(report => 
                           string.CompareOrdinal(report.PeriodEndDate,
                           periodEndDate) <= 0)
                       ?? reports[0];

            return new PortfolioNavigationTargetDto(
                (byte)group.Key.SourceType,
                (byte)group.Key.AuditStatus,
                target.DisclosureId,
                target.PeriodEndDate);
        })
        .ToList();

        int[] childCompanyIds =
            positions
                .Where(position =>
                    position.ChildCompanyId.HasValue)
                .Select(position =>
                    position.ChildCompanyId!.Value)
                .Distinct()
                .ToArray();

        int[] listedChildCompanyIds = positions
             .Where(position => position.IsListed &&
                                position.ChildCompanyId.HasValue)
             .Select(position => position.ChildCompanyId!.Value)
             .Distinct()
             .ToArray();

        int[] priceCompanyIds = listedChildCompanyIds
                                 .Append(parentCompanyId)
                                 .Distinct()
                                 .ToArray();

        IReadOnlyDictionary<int, MarketPriceSnapshot> currentPrices =
            new Dictionary<int, MarketPriceSnapshot>();

        if (isLatestPortfolio)
        {
            currentPrices =
                await marketPriceProvider
                    .GetPricesAsOfAsync(
                        priceCompanyIds,
                        evaluationDate,
                        cancellationToken)
                    .ConfigureAwait(false);
        }

        decimal? currentSharePrice = null;
        string? currentSharePriceTradeDate = null;

        if (
            isLatestPortfolio &&
            currentPrices.TryGetValue(
                parentCompanyId,
                out MarketPriceSnapshot? parentPrice))
        {
            currentSharePrice = parentPrice.LastPrice ?? parentPrice.ClosingPrice;

            currentSharePriceTradeDate = parentPrice.TradeDate;
        }
        var companyIdSet = childCompanyIds.ToHashSet();

        var companyRows =
            await dbContext.CompanyMaster
                .AsNoTracking()
                .Select(company => new
                {
                    company.CompanyId,
                    company.Symbol,
                    company.CompanyName,
                })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        var companies =
            companyRows
                .Where(company =>
                    companyIdSet.Contains(
                        company.CompanyId))
                .ToDictionary(company =>
                    company.CompanyId);

        var rows =
            positions
                .Select(position =>
                {
                    string? symbol = null;
                    string? companyName = null;
                    decimal? currentPrice = null;
                    decimal? currentValue = null;
                    string? currentPriceTradeDate = null;
                    bool usesCurrentMarketPrice = false;
                    if (
                        position.ChildCompanyId.HasValue &&
                        companies.TryGetValue(
                            position.ChildCompanyId.Value,
                            out var company))
                    {
                        symbol = company.Symbol;
                        companyName = company.CompanyName;
                    }
                    MarketPriceSnapshot? marketPrice = null;

                    if (position.IsListed &&
                        position.ChildCompanyId.HasValue)
                    {
                        currentPrices.TryGetValue(
                            position.ChildCompanyId.Value,
                            out marketPrice);
                    }

                    var valuation = isLatestPortfolio
                        ? PortfolioPositionValuationCalculator.Calculate(
                            position,
                            marketPrice)
                        : default;

                    currentPrice = valuation.CurrentPrice;
                    currentValue = valuation.CurrentValue;
                    currentPriceTradeDate = valuation.CurrentPriceTradeDate;
                    usesCurrentMarketPrice = valuation.UsesCurrentMarketPrice;
                    return new PortfolioPositionDto(
                        position.Id,
                        position.RowSequence,
                        position.ChildCompanyId,
                        position.RawCompanyName,
                        position.FSortName,
                        position.IsListed,
                        symbol,
                        companyName,
                        position.Capital,
                        position.NominalValue,
                        position.BeginningQuantity,
                        position.BeginningCost,
                        position.BeginningMarketValue,
                        position.ChangeQuantity,
                        position.ChangeCost,
                        position.ChangeMarketValue,
                        position.OwnershipPercent,
                        position.EndingQuantity,
                        position.EndingCost,
                        position.EndingMarketValue,
                        position.EndingCostPerShare,
                        position.EndingMarketPrice,
                        position.IncreaseDecrease,
                        position.Notes)
                    {
                        EndingNetSaleValue = position.EndingNetSaleValue,
                        AssetType = (byte?)position.AssetType,
                        CurrentPrice = currentPrice,
                        CurrentValue = currentValue,
                        CurrentPriceTradeDate = currentPriceTradeDate,
                        UsesCurrentMarketPrice = usesCurrentMarketPrice,
                    };
                })
                .ToList();

        decimal? listedReportedMarketValue =
            positions
                .Where(position =>
                    position.IsListed &&
                    position.EndingMarketValue.HasValue)
                .Select(position =>
                    position.EndingMarketValue)
                .Sum();

        decimal? unlistedReportedValue =
            positions
                .Where(position =>
                    !position.IsListed &&
                    position.EndingCost.HasValue)
                .Select(position =>
                    position.EndingCost)
                .Sum();
        PortfolioValuationAggregate? aggregate = isLatestPortfolio
            ? PortfolioValuationAggregator.Calculate(
                parentCompanyId,
                positions,
                registeredCapital,
                currentPrices,
                useCurrentShareOrUnitCount: true,
                currentShareOrUnitCount: currentShareOrUnitCount)
            : null;

        decimal? currentListedValue = aggregate?.ListedValue;
        decimal? currentPortfolioValue = aggregate?.PortfolioValue;
        decimal? currentPortfolioValuePerShare = aggregate?.ValuePerShare;

        currentSharePrice = aggregate?.SharePrice;
        currentSharePriceTradeDate = aggregate?.PriceTradeDate;

        if (aggregate is not null &&
            transaction is not null)
        {
            DateTime tomorrow = evaluationDate
                .AddDays(1)
                .ToDateTime(TimeOnly.MinValue);

            Guid? latestMonthlyDisclosureId =
                await dbContext.InvestmentPortfolioPositions
                    .AsNoTracking()
                    .Where(p =>
                        p.ParentCompanyId == parentCompanyId &&
                        p.SourceType == liveSourceType &&
                        p.PublishDateTime.HasValue &&
                        p.PublishDateTime.Value < tomorrow)
                    .OrderByDescending(p => p.PeriodEndDate)
                    .ThenByDescending(p => p.PublishDateTime)
                    .ThenByDescending(p => p.TracingNo)
                    .Select(p => (Guid?)p.DisclosureId)
                    .FirstOrDefaultAsync(cancellationToken);

            var active = await dbContext.PortfolioValuationSnapshots
                .AsNoTracking()
                .Where(s => s.CompanyId == parentCompanyId)
                .OrderByDescending(s => s.PeriodEndDate)
                .FirstOrDefaultAsync(cancellationToken);

            if (active is not null &&
                active.FrozenAt == null &&
                active.PeriodEndDate == periodEndDate &&
                active.CurrentDisclosureId == query.DisclosureId &&
                latestMonthlyDisclosureId == query.DisclosureId &&
                active.CurrentValuationAsOfDate <= evaluationDate)
            {
                bool changed =
                    active.CurrentRegisteredCapital != aggregate.RegisteredCapital ||
                    active.CurrentListedValue != Math.Round(aggregate.ListedValue, 6) ||
                    active.CurrentUnlistedValue != Math.Round(aggregate.UnlistedValue, 6) ||
                    active.CurrentPortfolioValue != Math.Round(aggregate.PortfolioValue, 6) ||
                    active.CurrentValuePerShare != aggregate.ValuePerShare ||
                    active.CurrentSharePrice != aggregate.SharePrice ||
                    active.CurrentPriceTradeDate != aggregate.PriceTradeDate ||
                    active.CurrentPriceToPortfolioValuePercent != aggregate.PriceToPortfolioValuePercent ||
                    active.CurrentListedPositionCount != aggregate.ListedPositionCount ||
                    active.CurrentPricedPositionCount != aggregate.PricedPositionCount;

                await snapshotService.UpsertAsync(
                    companyId: parentCompanyId,
                    periodEndDate: periodEndDate,
                    disclosureId: query.DisclosureId,
                    valuation: aggregate,
                    valuationAsOfDate: evaluationDate,
                    cancellationToken: cancellationToken);

                if (changed)
                {
                    await calculationChangeService.MarkChangedAsync(
                        parentCompanyId,
                        "PortfolioPerformance",
                        cancellationToken);
                }
            }

            await transaction.CommitAsync(cancellationToken);
        }

        logger.LogInformation("Portfolio handler returning response");
        return new PortfolioReportDto(
                  firstPosition.DisclosureId,
                  firstPosition.TracingNo,
                  parentCompanyId,
                  periodEndDate,
                  firstPosition.PublishDateTime,
                  (byte)sourceType,
                  (byte)auditStatus,
                  previousDisclosureId,
                  nextDisclosureId,
                  navigationTargets,
                  listedReportedMarketValue,
                  unlistedReportedValue,
                  rows)
        {
            IsLatestPortfolio = isLatestPortfolio,
            RelatedPortfolios = relatedPortfolios,
            CurrentListedValue = currentListedValue,
            CurrentPortfolioValue = currentPortfolioValue,
            RegisteredCapital = registeredCapital,
            CurrentPortfolioValuePerShare = currentPortfolioValuePerShare,
            CurrentSharePrice = currentSharePrice,
            CurrentSharePriceTradeDate = currentSharePriceTradeDate,
        };
        });
    }
}
