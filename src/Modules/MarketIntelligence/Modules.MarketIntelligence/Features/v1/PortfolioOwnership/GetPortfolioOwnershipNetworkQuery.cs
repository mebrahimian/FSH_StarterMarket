using Mediator;

namespace FSH.Modules.MarketIntelligence.Contracts.v1.PortfolioOwnership;

public sealed record GetPortfolioOwnershipNetworkQuery(
    int CompanyId,
    string Mode = "portfolio")
    : IQuery<PortfolioOwnershipNetworkDto?>;

public sealed record PortfolioOwnershipNetworkDto(
    int CompanyId,
    string? Symbol,
    string CompanyName,
    string PeriodEndDate,
    decimal? TotalMarketValue,
    int TotalHoldingCount,
    int ValuedHoldingCount,
    IReadOnlyList<PortfolioOwnershipNetworkItemDto> Holdings);

public sealed record PortfolioOwnershipNetworkItemDto(
    int HoldingAssetId,
    int? ListedCompanyId,
    int? UnlistedCompanyId,
    string? Symbol,
    string CompanyName,
    string? IndustryId,
    string? IndustryName,
    string? IndustryGroupId,
    string? IndustryGroupName,
    decimal Quantity,
    decimal? OwnershipPercent,
    long? Price,
    DateOnly? PriceTradeDate,
    decimal? MarketValue,
    decimal? WeightPercent,
    decimal? MonthlyChangePercent,
    decimal? AnnualChangePercent,
    int MovementType);