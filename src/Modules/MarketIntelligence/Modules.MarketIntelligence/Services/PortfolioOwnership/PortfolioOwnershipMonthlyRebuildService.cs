using System.Globalization;
using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using FSH.Modules.MarketIntelligence.Services.Calculations;
using FSH.Modules.MarketIntelligence.Services.MarketData;
using FSH.Modules.MarketIntelligence.Services.Portfolio;
using Microsoft.EntityFrameworkCore;
using static FSH.Framework.BuildingBlocks.Shared.Globalization.PersianTextNormalizer;

namespace FSH.Modules.MarketIntelligence.Services.PortfolioOwnership;

public sealed class PortfolioOwnershipMonthlyRebuildService(
    MarketIntelligenceDbContext dbContext,
    DailyPriceMarketPriceProvider priceProvider)
{
    private const string StartMonth = "1399/01";

    private sealed record MonthlyBalance(
        PortfolioValuationReportRef Report,
        DateOnly AsOfDate,
        int MonthIndex,
        Dictionary<int, decimal> Quantities);

    public async Task<int> RunAsync(
        int parentCompanyId,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            parentCompanyId);

        var strategy =
            dbContext.Database.CreateExecutionStrategy();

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

            int count = await RefreshLockedAsync(
                parentCompanyId,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return count;
        });
    }

    // Also used by the existing holding history workflow.
    // The caller must already hold the company lock
    // and an active database transaction.

    internal async Task<int> RefreshLockedAsync(
        int parentCompanyId,
        CancellationToken cancellationToken = default)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "An active transaction is required.");
        }

        string? parentSymbol = await dbContext.CompanyMaster
            .AsNoTracking()
            .Where(x => x.CompanyId == parentCompanyId)
            .Select(x => x.Symbol)
            .SingleOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(parentSymbol))
        {
            throw new InvalidOperationException(
                $"Parent symbol not found. " +
                $"CompanyId={parentCompanyId}");
        }

        parentSymbol = NormalizeForMatch(parentSymbol);

        var reports =
            await PortfolioValuationReportSelector.GetReportsAsync(
                dbContext,
                cancellationToken,
                parentCompanyId);

        var monthlyReports = reports
            .Where(x =>
                x.PeriodEndDate.Length == 10 &&
                string.CompareOrdinal(
                    x.PeriodEndDate[..7],
                    StartMonth) >= 0)
            .GroupBy(x => x.PeriodEndDate[..7])
            .Select(g => g
                .OrderByDescending(x => x.PublishDateTime)
                .ThenByDescending(x => x.PeriodEndDate)
                .ThenByDescending(x => x.TracingNo)
                .First())
            .OrderBy(x => x.PeriodEndDate,
                StringComparer.Ordinal)
            .ToList();

        if (monthlyReports.Count == 0)
        {
            return 0;
        }

        // Existing compressed holding history.

        var history = await dbContext
            .InvestmentPortfolioHoldingPeriods
            .AsNoTracking()
            .Where(x => x.ParentSymbol == parentSymbol)
            .ToListAsync(cancellationToken);

        if (history.Count == 0)
        {
            bool isFund = await dbContext.InvestmentPortfolioPositions
                .AnyAsync(x =>
                    x.ParentCompanyId == parentCompanyId &&
                    x.SourceType == PortfolioSourceType.FundPortfolio,
                    cancellationToken);

            if (isFund)
            {
                bool hasStockPositions =
                    await dbContext.InvestmentPortfolioPositions
                       .AnyAsync(x =>
                         x.ParentCompanyId == parentCompanyId &&
                         x.SourceType == PortfolioSourceType.FundPortfolio &&
                         x.AssetType == null &&
                         x.ChildCompanyId.HasValue &&
                         x.EndingQuantity.HasValue &&
                         x.EndingQuantity.Value != 0m,
                         cancellationToken);
                if (!hasStockPositions)
                {
                    return 0;
                }
            }

            throw new InvalidOperationException(
                $"Holding history is missing. " +
                $"CompanyId={parentCompanyId}");
        }

        var orderedHistory = history
            .OrderBy(x => x.ChangeDate,
                StringComparer.Ordinal)
            .ThenBy(x => x.Id)
            .ToList();

        int[] assetIds = history
            .Select(x => x.HoldingAssetId)
            .Distinct()
            .ToArray();

        var assets = await dbContext.PortfolioHoldingAssets
            .AsNoTracking()
            .Where(x => assetIds.Contains(x.Id))
            .ToDictionaryAsync(
                x => x.Id,
                cancellationToken);

        int[] listedCompanyIds = assets.Values
            .Where(x => x.ListedCompanyId.HasValue)
            .Select(x => x.ListedCompanyId!.Value)
            .Distinct()
            .ToArray();

        // Resolve instruments using the authorized company view.

        var instrumentRows = await dbContext.Database
            .SqlQueryRaw<OwnershipInstrumentRef>(
                """
                SELECT
                    CompanyId,
                    InstrumentId,
                    MonthlyPeriodEndDate,
                    RegisteredCapitalMillionRial,
                    UnregisteredCapitalMillionRial
                FROM marketintelligence.CompanyProfileView
                """)
            .ToListAsync(cancellationToken);

        var instrumentLookup = instrumentRows
            .Where(x =>
                listedCompanyIds.Contains(x.CompanyId))
            .GroupBy(x => x.CompanyId)
            .Where(g => g.Count() == 1)
            .ToDictionary(
                g => g.Key,
                g => g.First().InstrumentId);

        var profileLookup = instrumentRows
            .Where(x => listedCompanyIds.Contains(x.CompanyId))
            .GroupBy(x => x.CompanyId)
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.First());

        int[] instrumentIds = instrumentLookup.Values
            .Distinct()
            .ToArray();

        var shareChanges = await dbContext
            .Set<InstrumentShareChange>()
            .AsNoTracking()
            .Where(x =>
                instrumentIds.Contains(x.InstrumentId))
            .ToListAsync(cancellationToken);

        var changesByInstrument = shareChanges
            .GroupBy(x => x.InstrumentId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(x => x.EffectiveDate)
                    .ToArray());

        // Expand compressed history into monthly balances.

        Dictionary<int, decimal> runningBalances = [];
        List<MonthlyBalance> balances = [];

        int historyIndex = 0;

        foreach (var report in monthlyReports)
        {
            cancellationToken.ThrowIfCancellationRequested();

            while (
                historyIndex < orderedHistory.Count &&
                string.CompareOrdinal(
                    orderedHistory[historyIndex].ChangeDate,
                    report.PeriodEndDate) <= 0)
            {
                var change = orderedHistory[historyIndex];

                runningBalances[change.HoldingAssetId] =
                    change.CurrentQuantity;

                historyIndex++;
            }

            var (date, monthIndex) =
                ParsePersianDate(report.PeriodEndDate);

            balances.Add(new MonthlyBalance(
                report,
                date,
                monthIndex,
                runningBalances
                    .Where(x => x.Value > 0m)
                    .ToDictionary(x => x.Key, x => x.Value)));
        }

        var monthlyLookup = balances.ToDictionary(
            x => x.MonthIndex);

        int latestMonthIndex = balances[^1].MonthIndex;
        string latestMonth = balances[^1].Report.PeriodEndDate[..7];

        // Read prices only for required comparison months.

        Dictionary<int,
            IReadOnlyDictionary<int, MarketPriceSnapshot>>
            pricesByMonth = [];

        foreach (var month in balances.Where(x =>
            x.MonthIndex == latestMonthIndex ||
            x.MonthIndex == latestMonthIndex - 1 ||
            x.MonthIndex == latestMonthIndex - 12))
        {
            pricesByMonth[month.MonthIndex] =
                await priceProvider.GetPricesAsOfAsync(
                    listedCompanyIds,
                    month.AsOfDate,
                    requireValidTrade: true,
                    cancellationToken: cancellationToken);
        }

        PortfolioOwnershipPeriodData GetPeriodData(
    MonthlyBalance month,
    int assetId)
        {
            decimal quantity =
                month.Quantities.GetValueOrDefault(assetId);

            var asset = assets[assetId];

            long? totalShares = null;
            decimal? registeredCapital = null;
            decimal? unregisteredCapital = null;
            long? price = null;
            DateOnly? tradeDate = null;

            if (asset.ListedCompanyId is int childCompanyId)
            {
                if (instrumentLookup.TryGetValue(
                        childCompanyId,
                        out int instrumentId))
                {
                    totalShares = ResolveTotalShares(
                        changesByInstrument.GetValueOrDefault(
                            instrumentId),
                        month.AsOfDate);
                }

                if (month.MonthIndex == latestMonthIndex &&
                    profileLookup.TryGetValue(
                        childCompanyId, out var profile) &&
                    string.Equals(
                        profile.MonthlyPeriodEndDate,
                        month.Report.PeriodEndDate,
                        StringComparison.Ordinal))
                {
                    registeredCapital =
                        profile.RegisteredCapitalMillionRial is > 0m
                            ? profile.RegisteredCapitalMillionRial
                            : null;

                    unregisteredCapital =
                        profile.UnregisteredCapitalMillionRial is >= 0m
                            ? profile.UnregisteredCapitalMillionRial
                            : null;

                    if (!totalShares.HasValue &&
                        registeredCapital is decimal capital &&
                        capital <= long.MaxValue / 1000m)
                    {
                        decimal shares = capital * 1000m;

                        if (decimal.Truncate(shares) == shares)
                        {
                            totalShares = (long)shares;
                        }
                    }
                }

                if (pricesByMonth[month.MonthIndex]
                    .TryGetValue(childCompanyId, out var market))
                {
                    if (market.ClosingPrice is > 0 &&
                        market.ClosingPrice <= long.MaxValue &&
                        decimal.Truncate(
                            market.ClosingPrice.Value) ==
                            market.ClosingPrice.Value)
                    {
                        price = (long)market.ClosingPrice.Value;
                    }

                    if (!string.IsNullOrWhiteSpace(
                            market.TradeDate))
                    {
                        tradeDate =
                            ParsePersianDate(
                                market.TradeDate).Date;
                    }
                }
            }

            return new PortfolioOwnershipPeriodData(
                month.Report.PeriodEndDate,
                month.Report.DisclosureId,
                quantity,
                totalShares,
                price,
                tradeDate,
                registeredCapital,
                unregisteredCapital);
        }

        bool? HasCapitalChange(
            int assetId,
            MonthlyBalance? previous,
            MonthlyBalance current)
        {
            if (previous is null ||
                !assets.TryGetValue(assetId, out var asset) ||
                asset.ListedCompanyId is not int childCompanyId ||
                !instrumentLookup.TryGetValue(
                    childCompanyId,
                    out int instrumentId) ||
                !changesByInstrument.TryGetValue(
                    instrumentId,
                    out var events))
            {
                return null;
            }

            bool hasChange = events.Any(x =>
                x.EffectiveDate > previous.AsOfDate &&
                x.EffectiveDate <= current.AsOfDate &&
                x.OldShares != x.NewShares);

            if (hasChange)
            {
                return true;
            }

            // No observed event is not proof of no change.

            return null;
        }

        List<PortfolioOwnershipMonthlySnapshot> snapshots = [];
        bool latestMonthHasNoComparableAssets = false;

        HashSet<int> previouslyHeld = [];

        MonthlyBalance? lastObservedMonth = null;

        foreach (var current in balances)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (current.MonthIndex != latestMonthIndex)
            {
                previouslyHeld.UnionWith(current.Quantities.Keys);
                lastObservedMonth = current;
                continue;
            }

            var previous = monthlyLookup.GetValueOrDefault(
                current.MonthIndex - 1);

            var previousYear = monthlyLookup.GetValueOrDefault(
                current.MonthIndex - 12);

            PortfolioOwnershipReportContinuity continuity;

            if (lastObservedMonth is null)
            {
                continuity =
                    PortfolioOwnershipReportContinuity.FirstReport;
            }
            else if (previous is not null)
            {
                continuity =
                    PortfolioOwnershipReportContinuity.Consecutive;
            }
            else
            {
                continuity =
                    PortfolioOwnershipReportContinuity.ReportGap;
            }

            // Include exited holdings and annual comparisons.

            var comparisonAssetIds = current.Quantities.Keys
                .Union(previous?.Quantities.Keys
                    ?? Enumerable.Empty<int>())
                .Union(previousYear?.Quantities.Keys
                    ?? Enumerable.Empty<int>())
                .Union(lastObservedMonth?.Quantities.Keys
                    ?? Enumerable.Empty<int>())
                .ToArray();
            if (current.MonthIndex == latestMonthIndex)
            {
                latestMonthHasNoComparableAssets =
                    comparisonAssetIds.Length == 0;
            }
            foreach (int assetId in comparisonAssetIds)
            {
                var currentData =
                    GetPeriodData(current, assetId);

                var previousData = previous is null
                    ? null
                    : GetPeriodData(previous, assetId);

                var previousYearData = previousYear is null
                    ? null
                    : GetPeriodData(previousYear, assetId);

                var snapshot =
                    PortfolioOwnershipSnapshotCalculator.Calculate(
                        parentCompanyId,
                        assetId,
                        currentData,
                        previousData,
                        previousYearData,
                        continuity,
                        HasCapitalChange(
                            assetId, previous, current),
                        HasCapitalChange(
                            assetId, previousYear, current),
                        previouslyHeld.Contains(assetId));

                snapshots.Add(snapshot);
            }

            previouslyHeld.UnionWith(current.Quantities.Keys);

            lastObservedMonth = current;
        }

        if (snapshots.Count == 0 &&
            !latestMonthHasNoComparableAssets)
        {
            string reportDetails = string.Join(", ",
                monthlyReports.Select(x => x.PeriodEndDate));

            string historyDetails = string.Join(", ",
                history.GroupBy(x => x.ChangeDate)
                    .OrderBy(x => x.Key)
                    .Select(g =>
                        $"{g.Key}: Total={g.Count()}, " +
                        $"Positive={g.Count(x => x.CurrentQuantity > 0m)}, " +
                        $"Zero={g.Count(x => x.CurrentQuantity == 0m)}"));

            string balanceDetails = string.Join(", ",
                balances.Select(x =>
                    $"{x.Report.PeriodEndDate}: {x.Quantities.Count}"));

            throw new InvalidOperationException(
                $"No ownership snapshots generated. " +
                $"CompanyId={parentCompanyId}, " +
                $"ParentSymbol={parentSymbol}, " +
                $"LatestMonth={latestMonth}, " +
                $"Reports=[{reportDetails}], " +
                $"History=[{historyDetails}], " +
                $"Balances=[{balanceDetails}], " +
                $"HistoryIndex={historyIndex}/{orderedHistory.Count}");
        }

        // Replace only ownership snapshots for this company.
        // The transaction protects existing rows on failure.

        await dbContext
            .Set<PortfolioOwnershipMonthlySnapshot>()
            .Where(x =>
                x.ParentCompanyId == parentCompanyId &&
                x.PeriodEndDate.StartsWith(latestMonth))
            .ExecuteDeleteAsync(cancellationToken);

        dbContext.Set<PortfolioOwnershipMonthlySnapshot>()
            .AddRange(snapshots);

        await dbContext.SaveChangesAsync(cancellationToken);

        return snapshots.Count;
    }

    private static long? ResolveTotalShares(
    InstrumentShareChange[]? events,
    DateOnly date)
    {
        if (events is null || events.Length == 0)
        {
            return null;
        }

        var previous = events
            .LastOrDefault(x => x.EffectiveDate <= date);

        var next = events
            .FirstOrDefault(x => x.EffectiveDate > date);

        if (previous is not null && next is not null)
        {
            if (previous.NewShares <= 0 ||
                previous.NewShares != next.OldShares)
            {
                return null;
            }

            return previous.NewShares;
        }

        if (previous is not null)
        {
            return previous.NewShares > 0
                ? previous.NewShares
                : null;
        }

        return next is not null && next.OldShares > 0
            ? next.OldShares
            : null;
    }

    private static (DateOnly Date, int MonthIndex)
        ParsePersianDate(string value)
    {
        string[] parts = value.Split('/');

        int year = int.Parse(
            parts[0], CultureInfo.InvariantCulture);

        int month = int.Parse(
            parts[1], CultureInfo.InvariantCulture);

        int day = int.Parse(
            parts[2], CultureInfo.InvariantCulture);

        PersianCalendar calendar = new();

        var date = DateOnly.FromDateTime(
            calendar.ToDateTime(
                year, month, day, 0, 0, 0, 0));

        return (date, year * 12 + month - 1);
    }

    public sealed class OwnershipInstrumentRef
    {
        public int CompanyId { get; init; }

        public int InstrumentId { get; init; }

        public string? MonthlyPeriodEndDate { get; init; }

        public decimal? RegisteredCapitalMillionRial { get; init; }

        public decimal? UnregisteredCapitalMillionRial { get; init; }
    }
}
