using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Features.v1.UserSubscriptions;
using FSH.Modules.MarketIntelligence.Services.Subscriptions;
using Mediator;
using Microsoft.EntityFrameworkCore;
using static FSH.Framework.BuildingBlocks.Shared.Globalization.PersianTextNormalizer;

namespace FSH.Modules.MarketIntelligence.Features.v1.Performance;

internal static class PerformanceAccess
{
    public static async Task<LatestDataAccessScope> GetScopeAsync(
        bool isPortfolio,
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

        var fixedSymbols = new HashSet<string>(
            StringComparer.Ordinal)
        {
            NormalizeForMatch("شستا"),
            NormalizeForMatch("وغدیر"),
            NormalizeForMatch("وبانک")
        };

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