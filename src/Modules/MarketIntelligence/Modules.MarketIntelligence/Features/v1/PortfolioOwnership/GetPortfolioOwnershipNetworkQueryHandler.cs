using FSH.Modules.MarketIntelligence.Contracts.v1.PortfolioOwnership;
using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Services.Portfolio;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace FSH.Modules.MarketIntelligence.Features.v1.PortfolioOwnership;

public sealed class GetPortfolioOwnershipNetworkQueryHandler(
    MarketIntelligenceDbContext dbContext,
    InstrumentTypes instrumentTypes)
    : IQueryHandler<
        GetPortfolioOwnershipNetworkQuery,
        PortfolioOwnershipNetworkDto?>
{
    public async ValueTask<PortfolioOwnershipNetworkDto?> Handle(
        GetPortfolioOwnershipNetworkQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.CompanyId <= 0)
        {
            return null;
        }

        string mode = query.Mode
            .Trim()
            .ToUpperInvariant();

        if (mode is not ("PORTFOLIO" or "FUND"))
        {
            return null;
        }

        bool isFundMode = mode == "FUND";

        bool isEligible = await dbContext.Database
            .SqlQuery<int>($"""
                    SELECT CompanyId AS [Value]
            
                    FROM marketintelligence.CompanyProfileView
                    WHERE CompanyId = {query.CompanyId}
                    AND
                    (
                      (
                      {isFundMode} = 1
                      AND CHARINDEX(
                      N',' + CONVERT(NVARCHAR(20), YVal) + N',',
                      {instrumentTypes.FundYValsLookup}
                      ) > 0
                      )
                      OR
                      (
                      {isFundMode} = 0
                      AND CHARINDEX(
                      N',' + CONVERT(NVARCHAR(20), YVal) + N',',
                      {instrumentTypes.FundYValsLookup}
                      ) = 0
                      AND MonthlyReportingType = 2
                   )
                )
                """)
            .AnyAsync(cancellationToken);

        if (!isEligible)
        {
            return null;
        }

        var company = await dbContext.CompanyMaster
            .AsNoTracking()
            .Where(x => x.CompanyId == query.CompanyId)
            .Select(x => new
            {
                x.CompanyId,
                x.Symbol,
                x.CompanyName
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (company is null)
        {
            return null;
        }

        string? latestPeriod = await dbContext
            .PortfolioOwnershipMonthlySnapshots
            .AsNoTracking()
            .Where(x => x.ParentCompanyId == query.CompanyId)
            .OrderByDescending(x => x.PeriodEndDate)
            .Select(x => x.PeriodEndDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (latestPeriod is null)
        {
            return null;
        }

        var rows = await (
            from snapshot in dbContext
                .PortfolioOwnershipMonthlySnapshots
                .AsNoTracking()

            join asset in dbContext
                .PortfolioHoldingAssets
                .AsNoTracking()

                on snapshot.HoldingAssetId equals asset.Id

            where snapshot.ParentCompanyId == query.CompanyId
                && snapshot.PeriodEndDate == latestPeriod
                && snapshot.CurrentQuantity > 0

            select new
            {
                snapshot.HoldingAssetId,
                snapshot.DisclosureId,
                asset.ListedCompanyId,
                asset.UnlistedCompanyId,
                asset.Symbol,
                asset.Name,

                snapshot.CurrentQuantity,
                snapshot.CurrentOwnershipPercent,

                snapshot.CurrentPrice,
                snapshot.CurrentPriceTradeDate,
                snapshot.CurrentMarketValue,

                snapshot.MonthlyAdjustedChangePercent,
                snapshot.AnnualAdjustedChangePercent,

                snapshot.MovementType
            })
            .ToListAsync(cancellationToken);

        // Resolve current listing status independently of the asset identity.
        var listedHoldingAssetIds = await PortfolioHoldingListingResolver
            .GetListedHoldingAssetIdsAsync(dbContext, cancellationToken);

        var childCompanyIds = rows
            .SelectMany(x => new[]
            {
                x.ListedCompanyId,
                x.UnlistedCompanyId
            })
            .Where(x => x.HasValue)
            .Select(x => x!.Value)
            .Distinct()
            .ToArray();

        var disclosureIds = rows
            .Select(x => x.DisclosureId)
            .Distinct()
            .ToArray();

        // Read the exact report used by each snapshot, for both company IDs.
        // Do not filter by the listing classification in the Codal report.
        var positions = await dbContext
            .InvestmentPortfolioPositions
            .AsNoTracking()
            .Where(p =>
                p.ParentCompanyId == query.CompanyId &&
                disclosureIds.Contains(p.DisclosureId) &&
                p.ChildCompanyId.HasValue &&
                childCompanyIds.Contains(p.ChildCompanyId.Value) &&
                p.AssetType == null &&
                p.EndingQuantity > 0)
            .Select(p => new
            {
                p.DisclosureId,
                p.ChildCompanyId,
                p.EndingMarketValue,
                p.EndingCost
            })
            .ToListAsync(cancellationToken);

        var positionsLookup = positions.ToLookup(
            p => (p.DisclosureId, p.ChildCompanyId));

        var valuations = rows.ToDictionary(
            x => x.HoldingAssetId,
            x =>
            {
                var assetPositions = new[]
                    {
                        x.ListedCompanyId,
                        x.UnlistedCompanyId
                    }
                    .Where(id => id.HasValue)
                    .Distinct()
                    .SelectMany(id =>
                        positionsLookup[(x.DisclosureId, id)])
                    .ToArray();

                decimal reportedMarketSum = 0m;
                decimal costSum = 0m;
                decimal fallbackSum = 0m;
                bool usesReportedMarket = false;
                bool usesCost = false;

                foreach (var position in assetPositions)
                {
                    decimal? market = position.EndingMarketValue;
                    decimal? cost = position.EndingCost;

                    if (market is > 0m)
                    {
                        reportedMarketSum += market.Value;
                        fallbackSum += market.Value;
                        usesReportedMarket = true;
                    }
                    else if (cost is > 0m)
                    {
                        fallbackSum += cost.Value;
                        usesCost = true;
                    }

                    if (cost is > 0m)
                    {
                        costSum += cost.Value;
                    }
                }

                // Codal amounts are in million Rial; network amounts are in Rial.
                decimal? reportedMarketValue = reportedMarketSum > 0m
                    ? reportedMarketSum * 1_000_000m
                    : null;

                decimal? costValue = costSum > 0m
                    ? costSum * 1_000_000m
                    : null;

                decimal? effectiveValue = null;
                string valuationBasis = "unknown";

                if (x.CurrentMarketValue is > 0m)
                {
                    // The snapshot values the entire aggregated holding.
                    // Do not add reported values or cost on top of it.
                    effectiveValue = x.CurrentMarketValue;
                    valuationBasis = "market";
                }
                else if (usesReportedMarket || usesCost)
                {
                    effectiveValue = fallbackSum * 1_000_000m;

                    if (usesReportedMarket && usesCost)
                    {
                        valuationBasis = "mixed";
                    }
                    else if (usesReportedMarket)
                    {
                        valuationBasis = "reportedMarket";
                    }
                    else if (usesCost)
                    {
                        valuationBasis = "cost";
                    }
                    else
                    {
                        valuationBasis = "unknown";
                    }
                }

                return new
                {
                    IsListed = listedHoldingAssetIds.Contains(x.HoldingAssetId),
                    ReportedMarketValue = reportedMarketValue,
                    CostValue = costValue,
                    EffectiveValue = effectiveValue,
                    ValuationBasis = valuationBasis
                };
            });

        decimal? totalEffectiveValue =
            valuations.Values.Any(v => v.EffectiveValue.HasValue)
                ? valuations.Values.Sum(v => v.EffectiveValue)
                : null;

        // Load company industry classifications.

        var companyIndustries = await dbContext
            .Set<CompanyIndustry>()
            .AsNoTracking()
            .Select(x => new
            {
                x.CompanyId,
                x.IndustryId,
                x.IndustryGroupId
            })
            .ToListAsync(cancellationToken);

        var industriesByCompany = companyIndustries
            .Where(x =>
                !string.IsNullOrWhiteSpace(x.IndustryId))
            .ToLookup(x => x.CompanyId);

        // Reuse the existing industry reference model.

        var industryReferences = await dbContext.Database
            .SqlQueryRaw<MarketIntelligenceModule.IndustryReferenceRow>(
                """
                SELECT
                    RTRIM(ind.IndustryId) AS IndustryId,
                    ind.IndustryName,
                    RTRIM(grp.IndustryGroupId) AS IndustryGroupId,
                    grp.IndustryGroupName
                FROM dbo.Industries ind
                LEFT JOIN dbo.IndustryGroups grp
                    ON grp.IndustryId = ind.IndustryId
                """)
            .ToListAsync(cancellationToken);

        var referencesByIndustry = industryReferences
            .ToLookup(
                x => x.IndustryId.Trim(),
                StringComparer.Ordinal);

        // Calculate total known market value.

        int valuedHoldingCount = rows.Count(
            x => x.CurrentMarketValue.HasValue
                && x.CurrentMarketValue.Value >= 0m);

        decimal? totalMarketValue =
            valuedHoldingCount == 0
                ? null
                : rows
                    .Where(x =>
                        x.CurrentMarketValue.HasValue &&
                        x.CurrentMarketValue.Value >= 0m)
                    .Sum(x => x.CurrentMarketValue!.Value);

        var holdings = rows
            .Select(x =>
            {
                decimal? weightPercent = null;

                if (totalMarketValue > 0m &&
                    x.CurrentMarketValue.HasValue &&
                    x.CurrentMarketValue.Value >= 0m)
                {
                    weightPercent =
                        x.CurrentMarketValue.Value
                        / totalMarketValue.Value
                        * 100m;
                }

                var valuation = valuations[x.HoldingAssetId];

                decimal? effectiveWeightPercent =
                    totalEffectiveValue is > 0m &&
                    valuation.EffectiveValue.HasValue
                        ? valuation.EffectiveValue.Value
                            / totalEffectiveValue.Value * 100m
                        : null;

                // Resolve company industry.

                var classifications = industriesByCompany[
                    x.ListedCompanyId
                    ?? x.UnlistedCompanyId
                    ?? 0]
                    .ToArray();

                if (classifications.Length == 0 &&
                    x.UnlistedCompanyId.HasValue)
                {
                    classifications = industriesByCompany[
                        x.UnlistedCompanyId.Value]
                        .ToArray();
                }

                string? industryId = null;
                string? industryName = null;
                string? industryGroupId = null;
                string? industryGroupName = null;

                var industryIds = classifications
                    .Select(c => c.IndustryId.Trim())
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();

                if (industryIds.Length == 1)
                {
                    industryId = industryIds[0];

                    var references =
                        referencesByIndustry[industryId];

                    industryName = references
                        .Select(r => r.IndustryName)
                        .FirstOrDefault();

                    var groupIds = classifications
                        .Where(c =>
                            !string.IsNullOrWhiteSpace(
                                c.IndustryGroupId))
                        .Select(c =>
                            c.IndustryGroupId!.Trim())
                        .Distinct(StringComparer.Ordinal)
                        .ToArray();

                    if (groupIds.Length == 1)
                    {
                        industryGroupId = groupIds[0];

                        industryGroupName = references
                            .Where(r =>
                                string.Equals(
                                    r.IndustryGroupId?.Trim(),
                                    industryGroupId,
                                    StringComparison.Ordinal))
                            .Select(r => r.IndustryGroupName)
                            .FirstOrDefault();
                    }
                }

                return new PortfolioOwnershipNetworkItemDto(
                    HoldingAssetId: x.HoldingAssetId,

                    ListedCompanyId: x.ListedCompanyId,
                    UnlistedCompanyId: x.UnlistedCompanyId,

                    Symbol: x.Symbol,
                    CompanyName: x.Name,

                    IndustryId: industryId,
                    IndustryName: industryName,
                    IndustryGroupId: industryGroupId,
                    IndustryGroupName: industryGroupName,

                    Quantity: x.CurrentQuantity,
                    OwnershipPercent:
                        x.CurrentOwnershipPercent,

                    Price: x.CurrentPrice,
                    PriceTradeDate: x.CurrentPriceTradeDate,

                    MarketValue: x.CurrentMarketValue,
                    WeightPercent: weightPercent,

                    MonthlyChangePercent:
                        x.MonthlyAdjustedChangePercent,

                    AnnualChangePercent:
                        x.AnnualAdjustedChangePercent,

                    MovementType: (int)x.MovementType,
                    ReportedMarketValue: valuation.ReportedMarketValue,
                    CostValue: valuation.CostValue,
                    EffectiveValue: valuation.EffectiveValue,
                    EffectiveWeightPercent: effectiveWeightPercent,
                    ValuationBasis: valuation.ValuationBasis,
                    IsListed: valuation.IsListed);
            })
            .OrderByDescending(x => x.EffectiveValue)
            .ThenBy(x => x.CompanyName)
            .ToList();

        return new PortfolioOwnershipNetworkDto(
            CompanyId: company.CompanyId,
            Symbol: company.Symbol,
            CompanyName: company.CompanyName,

            PeriodEndDate: latestPeriod,

            TotalMarketValue: totalMarketValue,

            TotalHoldingCount: holdings.Count,
            ValuedHoldingCount: valuedHoldingCount,

            Holdings: holdings,
            TotalEffectiveValue: totalEffectiveValue);
    }
}
