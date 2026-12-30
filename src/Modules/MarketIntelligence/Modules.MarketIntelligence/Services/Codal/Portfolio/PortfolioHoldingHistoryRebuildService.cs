using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using FSH.Modules.MarketIntelligence.Services.Calculations;
using static FSH.Framework.BuildingBlocks.Shared.Globalization.PersianTextNormalizer;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Portfolio;

public sealed class PortfolioHoldingHistoryRebuildService(
    MarketIntelligenceDbContext dbContext,
    InvestmentPortfolioProcessor portfolioProcessor,
    InstrumentTypes instrumentTypes)
{
    public async Task<int> RebuildAsync(
        int parentCompanyId,
        CancellationToken cancellationToken = default)
    {
        int isHolding = await dbContext.Database
            .SqlQuery<int>($"""
                SELECT CASE WHEN EXISTS
                (
                    SELECT 1
                    FROM marketintelligence.CompanyProfileView
                    WHERE CompanyId = {parentCompanyId}
                    AND
                    (
                        MonthlyReportingType = 2
                        OR CHARINDEX(
                            N',' + CONVERT(NVARCHAR(20), YVal) + N',',
                            {instrumentTypes.FundYValsLookup}
                        ) > 0
                    )
                )
                THEN 1 ELSE 0 END AS [Value]
                """)
            .SingleAsync(cancellationToken);

        if (isHolding != 1)
        {
            throw new InvalidOperationException(
                $"Company is not classified as a holding. " +
                $"ParentCompanyId={parentCompanyId}");
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();

            await using var transaction =
                await dbContext.Database.BeginTransactionAsync(
                    cancellationToken);

            await CalculationCompanyLock.AcquireAsync(
                dbContext,
                parentCompanyId,
                "PortfolioHoldingHistory",
                cancellationToken);

            int processedMonths = await RebuildLockedAsync(
                parentCompanyId,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return processedMonths;
        });
    }

    internal async Task<int> RebuildLockedAsync(
        int parentCompanyId,
        CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Holding history rebuild requires an active transaction.");
        }

        string? parentSymbol = await dbContext.CompanyMaster
            .AsNoTracking()
            .Where(x =>
                x.CompanyId == parentCompanyId &&
                x.IsListed)
            .Select(x => x.Symbol)
            .SingleOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(parentSymbol))
        {
            throw new InvalidOperationException(
                $"Parent company symbol not found. CompanyId={parentCompanyId}");
        }

        parentSymbol = NormalizeForMatch(parentSymbol);

        const string effectiveFromMonth = "1399/01";

        List<InvestmentPortfolioPosition> positions =
            await dbContext.InvestmentPortfolioPositions
                .AsNoTracking()
                .Where(x =>
                    x.ParentCompanyId == parentCompanyId &&
                    (x.SourceType == PortfolioSourceType.MonthlyActivity ||
                     x.SourceType == PortfolioSourceType.FundPortfolio))
                .ToListAsync(cancellationToken);

        var monthlyPortfolios = positions
            .Where(x => x.PeriodEndDate.Length >= 7)
            .GroupBy(x => x.PeriodEndDate[..7])
            .Select(month => month
                .GroupBy(x => new
                {
                    x.PeriodEndDate,
                    x.TracingNo
                })
                .OrderByDescending(report =>
                    report.Max(x => x.PublishDateTime))
                .ThenByDescending(report => report.Key.PeriodEndDate)
                .ThenByDescending(report => report.Key.TracingNo)
                .First()
                .ToList())
            .OrderBy(portfolio => portfolio[0].PeriodEndDate)
            .ToList();

        var selectedPortfolios = monthlyPortfolios
            .Where(portfolio =>
                string.CompareOrdinal(
                    portfolio[0].PeriodEndDate[..7],
                    effectiveFromMonth) >= 0)
            .ToList();

        if (selectedPortfolios.Count == 0)
        {
            return 0;
        }

        // Recalculate from FromDate through the latest portfolio.

        var portfoliosToRecalculate = monthlyPortfolios
            .Where(portfolio =>
                string.CompareOrdinal(
                    portfolio[0].PeriodEndDate[..7],
                    effectiveFromMonth) >= 0)
            .ToList();

        List<InvestmentPortfolioHoldingPeriod> existingChanges =
            await dbContext.InvestmentPortfolioHoldingPeriods
                .Where(x => x.ParentSymbol == parentSymbol)
                .ToListAsync(cancellationToken);

        var changesToReplace = existingChanges
            .Where(change =>
                change.ChangeDate.Length >= 7 &&
                string.CompareOrdinal(
                    change.ChangeDate[..7],
                    effectiveFromMonth) >= 0)
            .ToList();

        dbContext.InvestmentPortfolioHoldingPeriods
            .RemoveRange(changesToReplace);

        await dbContext.SaveChangesAsync(cancellationToken);

        IReadOnlyList<InvestmentPortfolioPosition> previousPortfolio = [];

        foreach (List<InvestmentPortfolioPosition> currentPortfolio
                 in portfoliosToRecalculate)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await portfolioProcessor.ApplyHoldingEntryExitAsync(
                parentSymbol,
                previousPortfolio,
                currentPortfolio,
                currentPortfolio[0].PeriodEndDate,
                cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);

            previousPortfolio = currentPortfolio;
        }

        // Validate final holding balances against the latest portfolio.

        List<InvestmentPortfolioPosition> latestPortfolio =
            portfoliosToRecalculate[^1]
            .Where(position =>
                 position.AssetType == null &&
                 !PortfolioChildCompanyResolver.IsExcludedPortfolioName(
                     position.RawCompanyName) &&
                     (position.SourceType != PortfolioSourceType.FundPortfolio ||
                     (position.ChildCompanyId.HasValue &&
                     position.EndingQuantity != 0m)))
            .ToList();

        var unresolvedPosition = latestPortfolio.FirstOrDefault(x =>
            !x.ChildCompanyId.HasValue ||
            !x.EndingQuantity.HasValue);

        if (unresolvedPosition is not null)
        {
            throw new InvalidOperationException(
                $"Latest portfolio has unresolved positions. " +
                $"CompanyId={parentCompanyId}, " +
                $"TracingNo={unresolvedPosition.TracingNo}, " +
                $"PeriodEndDate={unresolvedPosition.PeriodEndDate}, " +
                $"SourceType={unresolvedPosition.SourceType}, " +
                $"AssetType={unresolvedPosition.AssetType}, " +
                $"RawCompanyName={unresolvedPosition.RawCompanyName}, " +
                $"ChildCompanyId={unresolvedPosition.ChildCompanyId}, " +
                $"EndingQuantity={unresolvedPosition.EndingQuantity}");
        }

        int[] childCompanyIds = latestPortfolio
            .Select(x => x.ChildCompanyId!.Value)
            .Distinct()
            .ToArray();

        List<PortfolioHoldingAsset> holdingAssets =
            await dbContext.PortfolioHoldingAssets
                .AsNoTracking()
                .Where(x =>
                    (x.ListedCompanyId.HasValue &&
                     childCompanyIds.Contains(x.ListedCompanyId.Value)) ||
                    (x.UnlistedCompanyId.HasValue &&
                     childCompanyIds.Contains(x.UnlistedCompanyId.Value)))
                .ToListAsync(cancellationToken);

        List<(int HoldingAssetId, decimal Quantity)> expectedRows = [];

        foreach (InvestmentPortfolioPosition position in latestPortfolio)
        {
            PortfolioHoldingAsset? asset = holdingAssets.SingleOrDefault(
                x => x.ListedCompanyId == position.ChildCompanyId ||
                     x.UnlistedCompanyId == position.ChildCompanyId);

            if (asset is null)
            {
                throw new InvalidOperationException(
                    $"Holding asset not found. " +
                    $"CompanyId={parentCompanyId}, " +
                    $"ChildCompanyId={position.ChildCompanyId}");
            }

            expectedRows.Add((
                asset.Id,
                position.EndingQuantity!.Value));
        }

        Dictionary<int, decimal> expectedBalances = expectedRows
            .GroupBy(x => x.HoldingAssetId)
            .ToDictionary(
                g => g.Key,
                g => Math.Max(0m, g.Sum(x => x.Quantity)));

        List<InvestmentPortfolioHoldingPeriod> finalChanges =
            await dbContext.InvestmentPortfolioHoldingPeriods
                .AsNoTracking()
                .Where(x => x.ParentSymbol == parentSymbol)
                .ToListAsync(cancellationToken);

        Dictionary<int, decimal> actualBalances = finalChanges
            .GroupBy(x => x.HoldingAssetId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .OrderByDescending(
                        x => x.ChangeDate,
                        StringComparer.Ordinal)
                    .First()
                    .CurrentQuantity);

        foreach (int assetId in expectedBalances.Keys.Union(actualBalances.Keys))
        {
            decimal expected = expectedBalances.GetValueOrDefault(assetId);
            decimal actual = actualBalances.GetValueOrDefault(assetId);

            if (expected != actual)
            {
                throw new InvalidOperationException(
                    $"Holding history does not match latest portfolio. " +
                    $"CompanyId={parentCompanyId}, " +
                    $"HoldingAssetId={assetId}, " +
                    $"Expected={expected}, Actual={actual}");
            }
        }

        return portfoliosToRecalculate.Count;
    }
}

public sealed record RebuildHoldingHistoryRequest(
    int ParentCompanyId);