using FSH.Modules.MarketIntelligence.Contracts.Dtos;
using FSH.Modules.MarketIntelligence.Contracts.v1.Performance;
using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using FSH.Modules.MarketIntelligence.Services.Subscriptions;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace FSH.Modules.MarketIntelligence.Features.v1.Performance;

public sealed class GetPerformanceHistoryQueryHandler(
    MarketIntelligenceDbContext dbContext,
    IMediator mediator,
    LatestDataAccessService latestDataAccessService)
    : IQueryHandler<
        GetPerformanceHistoryQuery,
        PerformanceHistoryResponse>
{
    public async ValueTask<PerformanceHistoryResponse> Handle(
        GetPerformanceHistoryQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            query.CompanyId);

        bool isFund = string.Equals(
            query.Mode,
            "fund",
            StringComparison.OrdinalIgnoreCase);

        bool isPortfolio = isFund || string.Equals(
            query.Mode,
            "portfolio",
            StringComparison.OrdinalIgnoreCase);

        bool isSales = string.Equals(
            query.Mode,
            "sales",
            StringComparison.OrdinalIgnoreCase);

        if (!isPortfolio && !isSales)
        {
            throw new ArgumentException(
                "Invalid performance mode.",
                nameof(query));
        }

        var scope = await PerformanceAccess.GetScopeAsync(
            isPortfolio,
            isFund,
            dbContext,
            mediator,
            latestDataAccessService,
            cancellationToken);

        bool hasLatestAccess =
            scope.CanAccessLatest(query.CompanyId);

        var company = await dbContext.CompanyMaster
            .AsNoTracking()
            .Where(x => x.CompanyId == query.CompanyId)
            .Select(x => new
            {
                x.Symbol,
                x.CompanyName
            })
            .SingleOrDefaultAsync(cancellationToken);

        // =============================================
        // Subscription access
        // =============================================

        bool isActualFund =
            isPortfolio &&
            await PerformanceAccess.FundCompanyIds(dbContext)
                .AnyAsync(
                    x => x == query.CompanyId,
                    cancellationToken);

        if (isPortfolio &&
            (!hasLatestAccess || isActualFund != isFund))
        {
            return new PerformanceHistoryResponse
            {
                CompanyId = query.CompanyId,
                Symbol = company?.Symbol,
                CompanyName = company?.CompanyName,
                IsLocked = true,
                HasLatestAccess = false
            };
        }

        // =============================================
        // Performance history
        // =============================================

        List<PerformanceSnapshotDto> items;

        if (isPortfolio)
        {
            var snapshots = await dbContext
                .PortfolioPerformanceSnapshots
                .AsNoTracking()
                .Where(x => x.CompanyId == query.CompanyId)
                .OrderBy(x => x.PeriodEndDate)
                .ToListAsync(cancellationToken);

            items = snapshots
                .Select(PerformanceSnapshotMapper.Map)
                .ToList();
        }
        else
        {
            var snapshots = await dbContext
                .SalesPerformanceSnapshots
                .AsNoTracking()
                .Where(x => x.CompanyId == query.CompanyId)
                .OrderBy(x => x.PeriodEndDate)
                .ToListAsync(cancellationToken);

            if (!hasLatestAccess && snapshots.Count > 0)
            {
                string latestMonth =
                    snapshots[^1].PeriodEndDate[..7];

                snapshots = snapshots
                    .Where(x => !x.PeriodEndDate.StartsWith(
                        latestMonth,
                        StringComparison.Ordinal))
                    .ToList();
            }

            items = snapshots
                .Select(PerformanceSnapshotMapper.Map)
                .ToList();
        }

        items = items
            .Where(x => string.CompareOrdinal(
                x.PeriodEndDate,
                "1399/01/01") >= 0)
            .ToList();

        // =============================================
        // Fiscal year metadata
        // =============================================

        if (items.Count > 0)
        {
            string[] periods = items
                .Select(x => x.PeriodEndDate)
                .Distinct()
                .ToArray();

            var fiscalDates = isPortfolio
                ? await (
                    from valuation in dbContext
                        .PortfolioValuationSnapshots.AsNoTracking()
                    join metadata in dbContext
                        .InvestmentPortfolioReportMetadata.AsNoTracking()
                        on (Guid?)valuation.CurrentDisclosureId
                        equals (Guid?)metadata.DisclosureId
                    where valuation.CompanyId == query.CompanyId
                        && periods.Contains(valuation.PeriodEndDate)
                        && metadata.SourceType ==
                            PortfolioSourceType.MonthlyActivity
                    select new
                    {
                        valuation.PeriodEndDate,
                        YearEndDate = metadata.YearEndToDate
                    })
                    .Distinct()
                    .ToListAsync(cancellationToken)
                : await dbContext.MonthlyActivitySummaries
                    .AsNoTracking()
                    .Where(x =>
                        x.CompanyId == query.CompanyId &&
                        periods.Contains(x.PeriodEndDate))
                    .Select(x => new
                    {
                        x.PeriodEndDate,
                        x.YearEndDate
                    })
                    .Distinct()
                    .ToListAsync(cancellationToken);

            var fiscalYearByPeriod = fiscalDates
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x.YearEndDate))
                .GroupBy(x => x.PeriodEndDate)
                .ToDictionary(
                    group => group.Key,
                    group =>
                    {
                        var dates = group
                            .Select(x => x.YearEndDate!.Trim())
                            .Distinct(StringComparer.Ordinal)
                            .ToArray();

                        return dates.Length == 1
                            ? dates[0]
                            : null;
                    });

            items = items
                .Select(item => item with
                {
                    FiscalYearEndDate =
                        fiscalYearByPeriod.GetValueOrDefault(
                            item.PeriodEndDate)
                })
                .ToList();
        }

        // =============================================
        // Latest market data
        // =============================================

        PerformanceMarketDataDto? marketData = null;

        if (hasLatestAccess)
        {
            var instrumentIds = await dbContext.Database
                .SqlQuery<int>(
                    $"""
                    SELECT DISTINCT InstrumentId AS [Value]
                    FROM marketintelligence.CompanyProfileView
                    WHERE CompanyId = {query.CompanyId}
                    """)
                .ToListAsync(cancellationToken);

            if (instrumentIds.Count == 1)
            {
                int instrumentId = instrumentIds[0];

                var price = await dbContext.DailyPrices
                    .AsNoTracking()
                    .Where(x =>
                        x.InstrumentId == instrumentId &&
                        x.Volume > 0 &&
                        x.ClosingPrice > 0)
                    .OrderByDescending(x => x.TradeDate)
                    .Select(x => new
                    {
                        x.ClosingPrice,
                        x.TradeDate
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (isFund)
                {
                    var nav = await dbContext
                        .InstrumentValuationHistory
                        .AsNoTracking()
                        .Where(x =>
                            x.InstrumentId == instrumentId &&
                            x.NavRedemption > 0 &&
                            x.NavSubscription > 0)
                        .OrderByDescending(x => x.ObservedDate)
                        .Select(x => new
                        {
                            x.NavRedemption,
                            x.NavSubscription,
                            x.NavTime,
                            x.ObservedDate
                        })
                        .FirstOrDefaultAsync(cancellationToken);

                    decimal? premiumPercent = null;

                    if (price is not null &&
                        nav is not null &&
                        nav.NavRedemption is decimal redemption &&
                        redemption > 0m)
                    {
                        premiumPercent =
                            (price.ClosingPrice - redemption)
                            / redemption * 100m;
                    }

                    marketData = new PerformanceMarketDataDto(
                        ClosingPrice: price?.ClosingPrice,
                        PriceDate: price?.TradeDate,
                        Eps: null,
                        Pe: null,
                        SectorPe: null,
                        ValuationDate: null,
                        NavRedemption: nav?.NavRedemption,
                        NavSubscription: nav?.NavSubscription,
                        NavDate: nav?.ObservedDate,
                        NavTime: nav?.NavTime,
                        NavPremiumPercent: premiumPercent);
                }
                else
                {
                    var valuation = await dbContext
                        .InstrumentValuationHistory
                        .AsNoTracking()
                        .Where(x => x.InstrumentId == instrumentId)
                        .OrderByDescending(x => x.ObservedDate)
                        .Select(x => new
                        {
                            x.Eps,
                            x.PE,
                            x.SectorPE,
                            x.ObservedDate
                        })
                        .FirstOrDefaultAsync(cancellationToken);

                    marketData = new PerformanceMarketDataDto(
                        price?.ClosingPrice,
                        price?.TradeDate,
                        valuation?.Eps,
                        valuation?.PE,
                        valuation?.SectorPE,
                        valuation?.ObservedDate);
                }
            }
        }

        // =============================================
        // Response
        // =============================================

        return new PerformanceHistoryResponse
        {
            CompanyId = query.CompanyId,
            Symbol = company?.Symbol,
            CompanyName = company?.CompanyName,
            IsLocked = false,
            HasLatestAccess = hasLatestAccess,
            MarketData = marketData,
            Items = items
        };
    }
}