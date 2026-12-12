using FSH.Framework.Core.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;

namespace FSH.Modules.MarketIntelligence.Domain;

public sealed class PortfolioOwnershipMonthlySnapshot :
    BaseEntity<int>,
    IGlobalEntity
{
    // Identity
    public int ParentCompanyId { get; init; }

    public int HoldingAssetId { get; init; }

    // Reporting periods
    public string PeriodEndDate { get; init; } = string.Empty;

    public string? PreviousPeriodEndDate { get; init; }

    public string? PreviousYearPeriodEndDate { get; init; }

    // Source disclosures
    public Guid DisclosureId { get; init; }

    public Guid? PreviousDisclosureId { get; init; }

    public Guid? PreviousYearDisclosureId { get; init; }

    // Actual holding quantities
    public decimal CurrentQuantity { get; init; }

    public decimal? PreviousQuantity { get; init; }

    public decimal? PreviousYearQuantity { get; init; }

    // Total outstanding shares
    public decimal? CurrentRegisteredCapitalMillionRial { get; init; }

    public decimal? CurrentUnregisteredCapitalMillionRial { get; init; }

    public long? CurrentTotalShares { get; init; }

    public long? PreviousTotalShares { get; init; }

    public long? PreviousYearTotalShares { get; init; }

    // Ownership percentages
    public decimal? CurrentOwnershipPercent { get; init; }

    public decimal? PreviousOwnershipPercent { get; init; }

    public decimal? PreviousYearOwnershipPercent { get; init; }

    // Raw historical prices
    public long? CurrentPrice { get; init; }

    public long? PreviousPrice { get; init; }

    public long? PreviousYearPrice { get; init; }

    // Actual price trade dates
    public DateOnly? CurrentPriceTradeDate { get; init; }

    public DateOnly? PreviousPriceTradeDate { get; init; }

    public DateOnly? PreviousYearPriceTradeDate { get; init; }

    // Actual market values in Rial
    public decimal? CurrentMarketValue { get; init; }

    public decimal? PreviousMarketValue { get; init; }

    public decimal? PreviousYearMarketValue { get; init; }

    // Raw quantity changes
    public decimal? MonthlyRawQuantityChange { get; init; }

    public decimal? AnnualRawQuantityChange { get; init; }

    public decimal? MonthlyRawChangePercent { get; init; }

    public decimal? AnnualRawChangePercent { get; init; }

    // Capital changes
    public bool? HasMonthlyCapitalChange { get; init; }

    public bool? HasAnnualCapitalChange { get; init; }

    public decimal? MonthlyAdjustmentFactor { get; init; }

    public decimal? AnnualAdjustmentFactor { get; init; }

    public PortfolioOwnershipCapitalAdjustmentStatus
        MonthlyAdjustmentStatus
    { get; init; }

    public PortfolioOwnershipCapitalAdjustmentStatus
        AnnualAdjustmentStatus
    { get; init; }

    // Quantities on current capital basis
    public decimal? PreviousAdjustedQuantity { get; init; }

    public decimal? PreviousYearAdjustedQuantity { get; init; }

    // Capital-adjusted historical prices
    public decimal? PreviousAdjustedPrice { get; init; }

    public decimal? PreviousYearAdjustedPrice { get; init; }

    // Comparable quantity changes
    public decimal? MonthlyAdjustedQuantityChange { get; init; }

    public decimal? AnnualAdjustedQuantityChange { get; init; }

    public decimal? MonthlyAdjustedChangePercent { get; init; }

    public decimal? AnnualAdjustedChangePercent { get; init; }

    // Ownership percentage point changes
    public decimal? MonthlyOwnershipPercentChange { get; init; }

    public decimal? AnnualOwnershipPercentChange { get; init; }

    // Movement classification
    public PortfolioOwnershipMovementType
        MovementType
    { get; init; }

    public PortfolioOwnershipReportContinuity
        Continuity
    { get; init; }

    public bool IsMinorChange { get; init; }

    // Calculation metadata
    public DateTimeOffset CalculatedAt { get; init; }
}
