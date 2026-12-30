using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Features.v1.UserSubscriptions;
using FSH.Modules.MarketIntelligence.Services.Subscriptions;
using Mediator;
using Microsoft.EntityFrameworkCore;
using static FSH.Framework.BuildingBlocks.Shared.Globalization.PersianTextNormalizer;

namespace FSH.Modules.MarketIntelligence.Features.v1.Performance;

internal static class PerformanceAccess
{
    public static IQueryable<int> FundCompanyIds(
        MarketIntelligenceDbContext dbContext)
    {
        return dbContext.Database.SqlQueryRaw<int>(
            """
            SELECT DISTINCT CompanyId AS [Value]
            FROM marketintelligence.CompanyProfileView
            WHERE YVal IN (N'305', N'315', N'380')
            """);
    }

    public static async Task<LatestDataAccessScope> GetScopeAsync(
        bool isPortfolio,
        bool isFund,
        MarketIntelligenceDbContext dbContext,
        IMediator mediator,
        LatestDataAccessService latestDataAccessService,
        CancellationToken cancellationToken)
    {
        if (!isPortfolio)
        {
            return await latestDataAccessService
                .GetScopeAsync(cancellationToken);
        }

        var selections = await mediator.Send(
            new GetMySubscriptionSelectionsQuery(),
            cancellationToken);

        if (isFund)
        {
            return new LatestDataAccessScope(
                selections.PlanKey == "premium",
                new HashSet<int>());
        }

        bool allCompanies =
            selections.PlanKey == "premium" &&
            selections.MaxPortfolioValuationSymbols == -1;

        if (allCompanies)
        {
            return new LatestDataAccessScope(
                true,
                new HashSet<int>());
        }

        int limit = selections.PlanKey == "free"
            ? 0
            : Math.Max(
                0,
                selections.MaxPortfolioValuationSymbols);

        var allowedIds = selections
            .SelectedPortfolioValuationCompanyIds
            .Take(limit)
            .Select(x => x.CompanyId)
            .ToHashSet();

        var fixedSymbols = PortfolioValuationDefaults.Symbols
            .Select(NormalizeForMatch)
            .ToHashSet(StringComparer.Ordinal);

        var companies = await dbContext.CompanyMaster
            .AsNoTracking()
            .Select(x => new
            {
                x.CompanyId,
                x.Symbol
            })
            .ToListAsync(cancellationToken);

        allowedIds.UnionWith(
            companies
            .Where(company =>
                 !string.IsNullOrWhiteSpace(company.Symbol) &&
                 fixedSymbols.Contains(
                     NormalizeForMatch(company.Symbol)))
            .Select(company => company.CompanyId));

        return new LatestDataAccessScope(
            false,
            allowedIds);
    }
}