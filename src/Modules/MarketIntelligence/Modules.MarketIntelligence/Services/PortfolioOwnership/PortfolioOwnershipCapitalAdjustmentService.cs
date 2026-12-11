using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;

namespace FSH.Modules.MarketIntelligence.Services.PortfolioOwnership;

public sealed record PortfolioOwnershipCapitalAdjustment(
    bool? HasCapitalChange,
    decimal? AdjustmentFactor,
    decimal? AdjustedQuantity,
    decimal? AdjustedPrice,
    PortfolioOwnershipCapitalAdjustmentStatus Status);

public static class PortfolioOwnershipCapitalAdjustmentService
{
    public static long? ResolveTotalShares(
        int instrumentId,
        DateOnly referenceDate,
        long referenceTotalShares,
        DateOnly targetDate,
        IReadOnlyList<InstrumentShareChange> shareChanges,
        bool isHistoryCoverageVerified)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            instrumentId);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            referenceTotalShares);

        ArgumentNullException.ThrowIfNull(shareChanges);

        if (referenceDate == targetDate)
        {
            return referenceTotalShares;
        }

        if (!isHistoryCoverageVerified)
        {
            return null;
        }

        DateOnly fromDate =
            referenceDate < targetDate
                ? referenceDate
                : targetDate;

        DateOnly toDate =
            referenceDate > targetDate
                ? referenceDate
                : targetDate;

        var changes = shareChanges
            .Where(x =>
                x.InstrumentId == instrumentId &&
                x.EffectiveDate > fromDate &&
                x.EffectiveDate <= toDate)
            .OrderBy(x => x.EffectiveDate)
            .ToList();

        if (changes.Any(x =>
                x.OldShares <= 0 ||
                x.NewShares <= 0))
        {
            return null;
        }

        if (changes
            .GroupBy(x => x.EffectiveDate)
            .Any(g => g.Count() > 1))
        {
            return null;
        }

        long totalShares = referenceTotalShares;

        if (targetDate > referenceDate)
        {
            foreach (InstrumentShareChange change in changes)
            {
                if (totalShares != change.OldShares)
                {
                    return null;
                }

                totalShares = change.NewShares;
            }
        }
        else
        {
            foreach (InstrumentShareChange change in
                     changes.AsEnumerable().Reverse())
            {
                if (totalShares != change.NewShares)
                {
                    return null;
                }

                totalShares = change.OldShares;
            }
        }

        return totalShares;
    }

    public static PortfolioOwnershipCapitalAdjustment Calculate(
        long? previousTotalShares,
        long? currentTotalShares,
        decimal? previousQuantity,
        long? previousPrice,
        bool? hasCapitalChange)
    {
        if (previousTotalShares is null or <= 0 ||
            currentTotalShares is null or <= 0)
        {
            return new PortfolioOwnershipCapitalAdjustment(
                hasCapitalChange,
                null,
                null,
                null,
                PortfolioOwnershipCapitalAdjustmentStatus.Unknown);
        }

        decimal factor =
            (decimal)currentTotalShares.Value /
            previousTotalShares.Value;

        if (factor != 1m && hasCapitalChange == false)
        {
            return new PortfolioOwnershipCapitalAdjustment(
                null,
                null,
                null,
                null,
                PortfolioOwnershipCapitalAdjustmentStatus.Unknown);
        }

        bool? detectedCapitalChange =
            factor != 1m
                ? true
                : hasCapitalChange;

        var status =
            factor == 1m && detectedCapitalChange == false
                ? PortfolioOwnershipCapitalAdjustmentStatus.NoChange
                : PortfolioOwnershipCapitalAdjustmentStatus.ShareRatioOnly;

        decimal? adjustedQuantity =
            previousQuantity * factor;

        decimal? adjustedPrice =
            previousPrice.HasValue
                ? previousPrice.Value / factor
                : null;

        return new PortfolioOwnershipCapitalAdjustment(
            detectedCapitalChange,
            factor,
            adjustedQuantity,
            adjustedPrice,
            status);
    }
}