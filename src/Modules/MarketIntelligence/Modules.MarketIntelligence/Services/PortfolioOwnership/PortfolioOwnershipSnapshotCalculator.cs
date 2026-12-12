using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;

namespace FSH.Modules.MarketIntelligence.Services.PortfolioOwnership;

public sealed record PortfolioOwnershipPeriodData(
    string PeriodEndDate,
    Guid DisclosureId,
    decimal Quantity,
    long? TotalShares,
    long? Price,
    DateOnly? PriceTradeDate,
    decimal? RegisteredCapitalMillionRial = null,
    decimal? UnregisteredCapitalMillionRial = null);

public static class PortfolioOwnershipSnapshotCalculator
{
    public static PortfolioOwnershipMonthlySnapshot Calculate(
        int parentCompanyId,
        int holdingAssetId,
        PortfolioOwnershipPeriodData current,
        PortfolioOwnershipPeriodData? previous,
        PortfolioOwnershipPeriodData? previousYear,
        PortfolioOwnershipReportContinuity continuity,
        bool? hasMonthlyCapitalChange,
        bool? hasAnnualCapitalChange,
        bool? hasPriorPositiveHolding)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            parentCompanyId);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            holdingAssetId);

        ArgumentNullException.ThrowIfNull(current);

        var monthlyAdjustment =
            PortfolioOwnershipCapitalAdjustmentService.Calculate(
                previous?.TotalShares,
                current.TotalShares,
                previous?.Quantity,
                previous?.Price,
                hasMonthlyCapitalChange);

        var annualAdjustment =
            PortfolioOwnershipCapitalAdjustmentService.Calculate(
                previousYear?.TotalShares,
                current.TotalShares,
                previousYear?.Quantity,
                previousYear?.Price,
                hasAnnualCapitalChange);

        decimal? currentOwnership =
            CalculateOwnershipPercent(current);

        decimal? previousOwnership =
            CalculateOwnershipPercent(previous);

        decimal? previousYearOwnership =
            CalculateOwnershipPercent(previousYear);

        var (movementType, isMinorChange) =
            ResolveMovement(
                current.Quantity,
                previous?.Quantity,
                monthlyAdjustment.AdjustedQuantity,
                monthlyAdjustment.Status,
                continuity,
                hasPriorPositiveHolding);

        return new PortfolioOwnershipMonthlySnapshot
        {
            ParentCompanyId = parentCompanyId,
            HoldingAssetId = holdingAssetId,

            PeriodEndDate = current.PeriodEndDate,
            PreviousPeriodEndDate =
                previous?.PeriodEndDate,
            PreviousYearPeriodEndDate =
                previousYear?.PeriodEndDate,

            DisclosureId = current.DisclosureId,
            PreviousDisclosureId =
                previous?.DisclosureId,
            PreviousYearDisclosureId =
                previousYear?.DisclosureId,

            // Raw quantities

            CurrentQuantity = current.Quantity,
            PreviousQuantity = previous?.Quantity,
            PreviousYearQuantity = previousYear?.Quantity,

            // Outstanding shares

            CurrentRegisteredCapitalMillionRial =
                current.RegisteredCapitalMillionRial,

            CurrentUnregisteredCapitalMillionRial =
                current.UnregisteredCapitalMillionRial,

            CurrentTotalShares = current.TotalShares,
            PreviousTotalShares = previous?.TotalShares,
            PreviousYearTotalShares = previousYear?.TotalShares,

            // Ownership percentages

            CurrentOwnershipPercent = currentOwnership,
            PreviousOwnershipPercent = previousOwnership,
            PreviousYearOwnershipPercent =
                previousYearOwnership,

            // Historical prices

            CurrentPrice = current.Price,
            PreviousPrice = previous?.Price,
            PreviousYearPrice = previousYear?.Price,

            CurrentPriceTradeDate =
                current.PriceTradeDate,
            PreviousPriceTradeDate =
                previous?.PriceTradeDate,
            PreviousYearPriceTradeDate =
                previousYear?.PriceTradeDate,

            // Market values in Rial

            CurrentMarketValue =
                CalculateMarketValue(current),

            PreviousMarketValue =
                CalculateMarketValue(previous),

            PreviousYearMarketValue =
                CalculateMarketValue(previousYear),

            // Raw monthly and annual changes

            MonthlyRawQuantityChange =
                CalculateDifference(
                    current.Quantity,
                    previous?.Quantity),

            AnnualRawQuantityChange =
                CalculateDifference(
                    current.Quantity,
                    previousYear?.Quantity),

            MonthlyRawChangePercent =
                CalculateChangePercent(
                    current.Quantity,
                    previous?.Quantity),

            AnnualRawChangePercent =
                CalculateChangePercent(
                    current.Quantity,
                    previousYear?.Quantity),

            // Capital changes

            HasMonthlyCapitalChange =
                monthlyAdjustment.HasCapitalChange,

            HasAnnualCapitalChange =
                annualAdjustment.HasCapitalChange,

            MonthlyAdjustmentFactor =
                monthlyAdjustment.AdjustmentFactor,

            AnnualAdjustmentFactor =
                annualAdjustment.AdjustmentFactor,

            MonthlyAdjustmentStatus =
                monthlyAdjustment.Status,

            AnnualAdjustmentStatus =
                annualAdjustment.Status,

            // Adjusted historical quantities and prices

            PreviousAdjustedQuantity =
                monthlyAdjustment.AdjustedQuantity,

            PreviousYearAdjustedQuantity =
                annualAdjustment.AdjustedQuantity,

            PreviousAdjustedPrice =
                monthlyAdjustment.AdjustedPrice,

            PreviousYearAdjustedPrice =
                annualAdjustment.AdjustedPrice,

            // Adjusted quantity changes

            MonthlyAdjustedQuantityChange =
                CalculateDifference(
                    current.Quantity,
                    monthlyAdjustment.AdjustedQuantity),

            AnnualAdjustedQuantityChange =
                CalculateDifference(
                    current.Quantity,
                    annualAdjustment.AdjustedQuantity),

            MonthlyAdjustedChangePercent =
                CalculateChangePercent(
                    current.Quantity,
                    monthlyAdjustment.AdjustedQuantity),

            AnnualAdjustedChangePercent =
                CalculateChangePercent(
                    current.Quantity,
                    annualAdjustment.AdjustedQuantity),

            // Ownership changes in percentage points

            MonthlyOwnershipPercentChange =
                CalculateDifference(
                    currentOwnership,
                    previousOwnership),

            AnnualOwnershipPercentChange =
                CalculateDifference(
                    currentOwnership,
                    previousYearOwnership),

            // Classification

            MovementType = movementType,
            Continuity = continuity,
            IsMinorChange = isMinorChange,

            CalculatedAt = DateTimeOffset.UtcNow
        };
    }

    private static decimal? CalculateOwnershipPercent(
        PortfolioOwnershipPeriodData? period)
    {
        if (period is null ||
            period.TotalShares is not > 0)
        {
            return null;
        }

        return period.Quantity /
            period.TotalShares.Value * 100m;
    }

    private static decimal? CalculateMarketValue(
        PortfolioOwnershipPeriodData? period)
    {
        if (period is null)
        {
            return null;
        }

        if (period.Quantity == 0m)
        {
            return 0m;
        }

        if (period.Price is not > 0)
        {
            return null;
        }

        return period.Quantity * period.Price.Value;
    }

    private static decimal? CalculateDifference(
        decimal? current,
        decimal? previous)
    {
        if (!current.HasValue ||
            !previous.HasValue)
        {
            return null;
        }

        return current.Value - previous.Value;
    }

    private static decimal? CalculateChangePercent(
        decimal? current,
        decimal? previous)
    {
        if (!current.HasValue ||
            previous is not > 0m)
        {
            return null;
        }

        return (current.Value - previous.Value) /
            previous.Value * 100m;
    }

    private static (
        PortfolioOwnershipMovementType MovementType,
        bool IsMinorChange)
        ResolveMovement(
            decimal currentQuantity,
            decimal? previousQuantity,
            decimal? adjustedPreviousQuantity,
            PortfolioOwnershipCapitalAdjustmentStatus
                adjustmentStatus,
            PortfolioOwnershipReportContinuity continuity,
            bool? hasPriorPositiveHolding)
    {
        // No preceding report in the available history.

        if (continuity ==
            PortfolioOwnershipReportContinuity.FirstReport)
        {
            if (currentQuantity > 0m)
            {
                return (
                    PortfolioOwnershipMovementType.InitialBalance,
                    false);
            }

            return (
                PortfolioOwnershipMovementType.Unchanged,
                false);
        }

        // Missing exact previous monthly report.

        if (continuity !=
            PortfolioOwnershipReportContinuity.Consecutive ||
            !previousQuantity.HasValue)
        {
            return (
                PortfolioOwnershipMovementType.UnconfirmedChange,
                false);
        }

        // No holding in either period.

        if (previousQuantity.Value == 0m &&
            currentQuantity == 0m)
        {
            return (
                PortfolioOwnershipMovementType.Unchanged,
                false);
        }

        // Entry or re-entry.

        if (previousQuantity.Value == 0m &&
            currentQuantity > 0m)
        {
            if (hasPriorPositiveHolding == true)
            {
                return (
                    PortfolioOwnershipMovementType.ReEntry,
                    false);
            }

            if (hasPriorPositiveHolding == false)
            {
                return (
                    PortfolioOwnershipMovementType.NewEntry,
                    false);
            }

            return (
                PortfolioOwnershipMovementType.UnconfirmedEntry,
                false);
        }

        // Confirmed exit between consecutive valid reports.

        if (previousQuantity.Value > 0m &&
            currentQuantity == 0m)
        {
            return (
                PortfolioOwnershipMovementType.FullExit,
                false);
        }

        // Do not interpret raw quantity changes as purchases
        // or sales when capital adjustment is unresolved.

        if (adjustmentStatus ==
            PortfolioOwnershipCapitalAdjustmentStatus.Unknown ||
            !adjustedPreviousQuantity.HasValue)
        {
            return (
                PortfolioOwnershipMovementType.UnconfirmedChange,
                false);
        }

        // Reuse the existing movement classifier.

        var classification =
            PortfolioOwnershipMovementClassifier.Classify(
                adjustedPreviousQuantity,
                currentQuantity,
                continuity);

        return (
            classification.MovementType,
            classification.IsMinorChange);
    }
}
