using FSH.Modules.MarketIntelligence.Contracts.Dtos;
using FSH.Modules.MarketIntelligence.Contracts.v1.Performance;
using FSH.Modules.MarketIntelligence.Data;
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

        bool isPortfolio = string.Equals(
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

        if (isPortfolio && !hasLatestAccess)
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

            // Exclude the latest available month
            // for users without latest-data access.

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

        return new PerformanceHistoryResponse
        {
            CompanyId = query.CompanyId,
            Symbol = company?.Symbol,
            CompanyName = company?.CompanyName,
            IsLocked = false,
            HasLatestAccess = hasLatestAccess,
            Items = items
        };
    }
}