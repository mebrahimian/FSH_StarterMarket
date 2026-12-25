namespace FSH.Modules.MarketIntelligence.Features.v1.UserSubscriptions;

internal static class PortfolioValuationDefaults
{
    public static IReadOnlyList<string> Symbols { get; } =
        Array.AsReadOnly(new[]
        {
            "شستا",
            "وغدیر",
            "وبانک"
        });
}