using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using FSH.Modules.MarketIntelligence.Services.MarketData;

namespace FSH.Modules.MarketIntelligence.Services.Portfolio;

public readonly record struct PortfolioPositionValuationResult(
    decimal? CurrentPrice,
    decimal? CurrentValue,
    string? CurrentPriceTradeDate,
    bool UsesCurrentMarketPrice);

public static class PortfolioPositionValuationCalculator
{
    public static PortfolioPositionValuationResult Calculate(
        InvestmentPortfolioPosition position,
        MarketPriceSnapshot? marketPrice)
    {
        ArgumentNullException.ThrowIfNull(position);

        bool isFund =
            position.SourceType == PortfolioSourceType.FundPortfolio;

        decimal? price =
            marketPrice?.LastPrice ??
            marketPrice?.ClosingPrice;

        if (isFund)
        {
            if (price is not > 0m)
            {
                price = marketPrice?.ClosingPrice;
            }

            if (position.IsListed &&
                position.EndingQuantity is > 0m &&
                price is > 0m)
            {
                return new(
                    price,
                    position.EndingQuantity.Value *
                        price.Value / 1_000_000m,
                    marketPrice?.TradeDate,
                    true);
            }

            return new(
                null,
                position.EndingNetSaleValue ??
                    position.EndingMarketValue ??
                    position.EndingCost,
                null,
                false);
        }

        if (!position.IsListed)
        {
            return new(
                null,
                position.EndingCost,
                null,
                false);
        }

        bool hasMarketPrice =
            price.HasValue &&
            position.EndingQuantity.HasValue;

        decimal? value =
            hasMarketPrice
                ? position.EndingQuantity!.Value *
                    price!.Value / 1_000_000m
                : position.EndingMarketValue;

        return new(
            price,
            value,
            marketPrice?.TradeDate,
            hasMarketPrice);
    }
}