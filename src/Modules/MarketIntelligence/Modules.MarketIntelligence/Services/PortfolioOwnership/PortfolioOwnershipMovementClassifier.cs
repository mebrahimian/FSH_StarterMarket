using FSH.Modules.MarketIntelligence.Domain.Enums;

namespace FSH.Modules.MarketIntelligence.Services.PortfolioOwnership;
public sealed record PortfolioOwnershipMovement(
    PortfolioOwnershipMovementType MovementType,
    PortfolioOwnershipReportContinuity Continuity,
    decimal? PreviousQuantity,
    decimal CurrentQuantity,
    decimal? QuantityChange,
    decimal? QuantityChangePercent,
    bool IsMinorChange)
{
    public bool IsComparableMonth =>
        Continuity ==
        PortfolioOwnershipReportContinuity.Consecutive;
}

public static class PortfolioOwnershipMovementClassifier
{
    private const decimal MinorChangeThreshold = 10_000m;

    public static PortfolioOwnershipMovement Classify(
        decimal? previousQuantity,
        decimal currentQuantity,
        PortfolioOwnershipReportContinuity continuity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            currentQuantity);

        if (previousQuantity.HasValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(
                previousQuantity.Value);
        }

        PortfolioOwnershipMovementType movementType;

        decimal? quantityChange =
            previousQuantity.HasValue
                ? currentQuantity - previousQuantity.Value
                : null;

        decimal? quantityChangePercent =
            previousQuantity is > 0
                ? quantityChange / previousQuantity.Value * 100m
                : null;

        if (!previousQuantity.HasValue)
        {
            movementType = currentQuantity == 0
                ? PortfolioOwnershipMovementType.Unchanged
                : continuity switch
                {
                    PortfolioOwnershipReportContinuity.FirstReport =>
                        PortfolioOwnershipMovementType.InitialBalance,

                    PortfolioOwnershipReportContinuity.Consecutive =>
                        PortfolioOwnershipMovementType.NewEntry,

                    _ =>
                        PortfolioOwnershipMovementType.UnconfirmedEntry
                };
        }
        else if (previousQuantity.Value == currentQuantity)
        {
            movementType =
                PortfolioOwnershipMovementType.Unchanged;
        }
        else if (previousQuantity.Value == 0)
        {
            movementType =
                PortfolioOwnershipMovementType.ReEntry;
        }
        else if (currentQuantity == 0)
        {
            movementType =
                PortfolioOwnershipMovementType.FullExit;
        }
        else if (currentQuantity > previousQuantity.Value)
        {
            movementType =
                PortfolioOwnershipMovementType.Increase;
        }
        else
        {
            movementType =
                PortfolioOwnershipMovementType.Decrease;
        }

        bool isMinorChange =
            (movementType ==
                PortfolioOwnershipMovementType.Increase ||
             movementType ==
                PortfolioOwnershipMovementType.Decrease) &&
            quantityChange.HasValue &&
            Math.Abs(quantityChange.Value) <
                MinorChangeThreshold;

        return new PortfolioOwnershipMovement(
            movementType,
            continuity,
            previousQuantity,
            currentQuantity,
            quantityChange,
            quantityChangePercent,
            isMinorChange);
    }
}