using FSH.Modules.MarketIntelligence.Data;
using Microsoft.EntityFrameworkCore;
using Modules.MarketIntelligence.Domain;

namespace FSH.Modules.MarketIntelligence.Services.Portfolio;

public sealed class PortfolioValuationSnapshotService(
    MarketIntelligenceDbContext dbContext)
{
    public async Task UpsertAsync(
        int companyId,
        string periodEndDate,
        Guid disclosureId,
        PortfolioValuationAggregate valuation,
        DateOnly valuationAsOfDate,
        PortfolioValuationAggregate? publicationValuation = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(periodEndDate);
        ArgumentNullException.ThrowIfNull(valuation);

        if (disclosureId == Guid.Empty)
        {
            throw new ArgumentException(
                "DisclosureId is required.",
                nameof(disclosureId));
        }

        var now = DateTimeOffset.UtcNow;

        var snapshot = await dbContext.PortfolioValuationSnapshots
            .FirstOrDefaultAsync(
                x => x.CompanyId == companyId &&
                     x.PeriodEndDate == periodEndDate,
                cancellationToken);

        if (snapshot is not null)
        {
            // Historical snapshots must not change silently.
            if (snapshot.FrozenAt.HasValue)
            {
                throw new InvalidOperationException(
                    "Frozen snapshots require an explicit historical rebuild.");
            }

            SetCurrent(
                snapshot,
                disclosureId,
                valuation,
                valuationAsOfDate,
                now);

            snapshot.UpdatedAt = now;
        }
        else
        {
            var previous = await dbContext.PortfolioValuationSnapshots
                .Where(x => x.CompanyId == companyId)
                .OrderByDescending(x => x.PeriodEndDate)
                .FirstOrDefaultAsync(cancellationToken);

            // Backfill must insert reporting periods chronologically.
            if (previous is not null &&
                string.CompareOrdinal(
                    previous.PeriodEndDate,
                    periodEndDate) >= 0)
            {
                throw new InvalidOperationException(
                    "New reporting periods must be inserted in chronological order.");
            }

            snapshot = new PortfolioValuationSnapshot
            {
                CompanyId = companyId,
                PeriodEndDate = periodEndDate,
                CreatedAt = now,
                UpdatedAt = now
            };

            if (previous is not null)
            {
                CopyToPrevious(snapshot, previous);

                previous.FrozenAt ??= now;
                previous.UpdatedAt = now;
            }

            SetCurrent(
                snapshot,
                disclosureId,
                valuation,
                valuationAsOfDate,
                now);
            if (publicationValuation is not null)
            {
                snapshot.PortfolioValueAtPublication =
                    publicationValuation.PortfolioValue;

                if (publicationValuation.SharePrice is decimal price &&
                    price == decimal.Truncate(price))
                {
                    snapshot.SharePriceAtPublication =
                        checked((long)price);
                }
            }

            dbContext.PortfolioValuationSnapshots.Add(snapshot);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> InsertHistoricalAsync(
    int companyId,
    string periodEndDate,
    Guid disclosureId,
    PortfolioValuationAggregate valuation,
    DateOnly valuationAsOfDate,
    CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(periodEndDate);
        ArgumentNullException.ThrowIfNull(valuation);

        if (disclosureId == Guid.Empty)
        {
            throw new ArgumentException(
                "DisclosureId is required.",
                nameof(disclosureId));
        }

        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Historical insertion requires an active transaction.");
        }

        var existingSnapshots =
    await dbContext.PortfolioValuationSnapshots
        .AsNoTracking()
        .Where(x => x.CompanyId == companyId)
        .ToListAsync(cancellationToken);

        bool exists = existingSnapshots.Any(x =>
            string.Equals(
                x.PeriodEndDate,
                periodEndDate,
                StringComparison.Ordinal));

        if (exists)
        {
            return false;
        }

        bool hasLaterSnapshot = existingSnapshots.Any(x =>
            string.CompareOrdinal(
                x.PeriodEndDate,
                periodEndDate) > 0);

        if (!hasLaterSnapshot)
        {
            throw new InvalidOperationException(
                $"Historical insertion requires a later snapshot. " +
                $"CompanyId={companyId}, " +
                $"Period={periodEndDate}");
        }

        var previous = existingSnapshots
            .Where(x =>
                string.CompareOrdinal(
                    x.PeriodEndDate,
                    periodEndDate) < 0)
            .OrderByDescending(
                x => x.PeriodEndDate,
                StringComparer.Ordinal)
            .FirstOrDefault();

        DateTimeOffset now = DateTimeOffset.UtcNow;

        var snapshot = new PortfolioValuationSnapshot
        {
            CompanyId = companyId,
            PeriodEndDate = periodEndDate,
            CreatedAt = now,
            UpdatedAt = now,
            FrozenAt = now
        };

        if (previous is not null)
        {
            CopyToPrevious(snapshot, previous);
        }

        SetCurrent(
            snapshot,
            disclosureId,
            valuation,
            valuationAsOfDate,
            now);

        dbContext.PortfolioValuationSnapshots.Add(snapshot);

        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }
    internal async Task RepairHistoricalAsync(
    int companyId,
    string periodEndDate,
    Guid disclosureId,
    PortfolioValuationAggregate valuation,
    DateOnly valuationAsOfDate,
    CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(periodEndDate);
        ArgumentNullException.ThrowIfNull(valuation);

        if (disclosureId == Guid.Empty)
        {
            throw new ArgumentException(
                "DisclosureId is required.",
                nameof(disclosureId));
        }

        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Historical repair requires an active transaction.");
        }

        var snapshot = await dbContext.PortfolioValuationSnapshots
            .SingleOrDefaultAsync(
                x => x.CompanyId == companyId &&
                     x.PeriodEndDate == periodEndDate,
                cancellationToken);

        if (snapshot is null)
        {
            throw new InvalidOperationException(
                $"Historical snapshot not found. " +
                $"CompanyId={companyId}, Period={periodEndDate}");
        }

        if (!snapshot.FrozenAt.HasValue)
        {
            throw new InvalidOperationException(
                "Active snapshots must use the incremental process.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;

        SetCurrent(
            snapshot,
            disclosureId,
            valuation,
            valuationAsOfDate,
            now);

        snapshot.UpdatedAt = now;

        var dependentSnapshots =
            await dbContext.PortfolioValuationSnapshots
                .Where(x =>
                    x.CompanyId == companyId &&
                    x.PreviousPeriodEndDate == periodEndDate)
                .ToListAsync(cancellationToken);

        foreach (var dependentSnapshot in dependentSnapshots)
        {
            CopyToPrevious(dependentSnapshot, snapshot);

            dependentSnapshot.UpdatedAt = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
    internal async Task<PortfolioValuationSnapshot> RebuildPeriodAsync(
        int companyId,
        string periodEndDate,
        Guid disclosureId,
        PortfolioValuationAggregate valuation,
        DateOnly valuationAsOfDate,
        PortfolioValuationSnapshot? previous,
        bool isHistorical,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(periodEndDate);
        ArgumentNullException.ThrowIfNull(valuation);

        if (disclosureId == Guid.Empty)
        {
            throw new ArgumentException(
                "DisclosureId is required.",
                nameof(disclosureId));
        }

        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Historical rebuild requires an active transaction.");
        }

        if (previous is not null &&
            (previous.CompanyId != companyId ||
             string.CompareOrdinal(
                 previous.PeriodEndDate,
                 periodEndDate) >= 0))
        {
            throw new InvalidOperationException(
                "Invalid previous snapshot.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;

        var snapshot = await dbContext.PortfolioValuationSnapshots
            .SingleOrDefaultAsync(
                x => x.CompanyId == companyId &&
                     x.PeriodEndDate == periodEndDate,
                cancellationToken);

        if (snapshot is null)
        {
            snapshot = new PortfolioValuationSnapshot
            {
                CompanyId = companyId,
                PeriodEndDate = periodEndDate,
                CreatedAt = now
            };

            dbContext.PortfolioValuationSnapshots.Add(snapshot);
        }

        SetCurrent(
            snapshot,
            disclosureId,
            valuation,
            valuationAsOfDate,
            now);

        if (previous is not null)
        {
            CopyToPrevious(snapshot, previous);
        }
        else
        {
            snapshot.PreviousDisclosureId = default;
            snapshot.PreviousPeriodEndDate = default;
            snapshot.PreviousRegisteredCapital = default;
            snapshot.PreviousListedValue = default;
            snapshot.PreviousUnlistedValue = default;
            snapshot.PreviousPortfolioValue = default;
            snapshot.PreviousValuePerShare = default;
            snapshot.PreviousSharePrice = default;
            snapshot.PreviousPriceTradeDate = default;
            snapshot.PreviousPriceToPortfolioValuePercent = default;
            snapshot.PreviousListedPositionCount = default;
            snapshot.PreviousPricedPositionCount = default;
            snapshot.PreviousValuationAsOfDate = default;
            snapshot.PreviousCalculatedAt = default;
        }

        snapshot.FrozenAt = isHistorical
            ? snapshot.FrozenAt ?? now
            : null;

        snapshot.UpdatedAt = now;

        await dbContext.SaveChangesAsync(cancellationToken);

        return snapshot;
    }
    private static void SetCurrent(
        PortfolioValuationSnapshot snapshot,
        Guid disclosureId,
        PortfolioValuationAggregate valuation,
        DateOnly valuationAsOfDate,
        DateTimeOffset calculatedAt)
    {
        snapshot.CurrentDisclosureId = disclosureId;

        snapshot.CurrentRegisteredCapital =
            valuation.RegisteredCapital;

        snapshot.CurrentListedValue =
            valuation.ListedValue;

        snapshot.CurrentUnlistedValue =
            valuation.UnlistedValue;

        snapshot.CurrentPortfolioValue =
            valuation.PortfolioValue;

        snapshot.CurrentValuePerShare =
            valuation.ValuePerShare;

        snapshot.CurrentSharePrice =
            valuation.SharePrice;

        snapshot.CurrentPriceTradeDate =
            valuation.PriceTradeDate;

        snapshot.CurrentPriceToPortfolioValuePercent =
            valuation.PriceToPortfolioValuePercent;

        snapshot.CurrentListedPositionCount =
            valuation.ListedPositionCount;

        snapshot.CurrentPricedPositionCount =
            valuation.PricedPositionCount;

        snapshot.CurrentValuationAsOfDate =
            valuationAsOfDate;

        snapshot.CurrentCalculatedAt =
            calculatedAt;
    }

    private static void CopyToPrevious(
        PortfolioValuationSnapshot target,
        PortfolioValuationSnapshot source)
    {
        target.PreviousDisclosureId =
            source.CurrentDisclosureId;

        target.PreviousPeriodEndDate =
            source.PeriodEndDate;

        target.PreviousRegisteredCapital =
            source.CurrentRegisteredCapital;

        target.PreviousListedValue =
            source.CurrentListedValue;

        target.PreviousUnlistedValue =
            source.CurrentUnlistedValue;

        target.PreviousPortfolioValue =
            source.CurrentPortfolioValue;

        target.PreviousValuePerShare =
            source.CurrentValuePerShare;

        target.PreviousSharePrice =
            source.CurrentSharePrice;

        target.PreviousPriceTradeDate =
            source.CurrentPriceTradeDate;

        target.PreviousPriceToPortfolioValuePercent =
            source.CurrentPriceToPortfolioValuePercent;

        target.PreviousListedPositionCount =
            source.CurrentListedPositionCount;

        target.PreviousPricedPositionCount =
            source.CurrentPricedPositionCount;

        target.PreviousValuationAsOfDate =
            source.CurrentValuationAsOfDate;

        target.PreviousCalculatedAt =
            source.CurrentCalculatedAt;
    }
}