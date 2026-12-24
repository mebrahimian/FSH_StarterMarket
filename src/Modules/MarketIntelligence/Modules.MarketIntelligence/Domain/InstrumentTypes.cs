namespace FSH.Modules.MarketIntelligence.Domain;

public sealed class InstrumentTypes
{
    public const string SectionName =
        "MarketIntelligence:InstrumentTypes";

    public IReadOnlyList<string> FundYVals { get; }

    public string FundYValsLookup { get; }

    public InstrumentTypes(string[] fundYVals)
    {
        ArgumentNullException.ThrowIfNull(fundYVals);

        if (fundYVals.Length == 0 ||
            fundYVals.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException(
                "FundYVals configuration is invalid.");
        }

        FundYVals = Array.AsReadOnly(
            fundYVals
                .Select(x => x.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToArray());

        FundYValsLookup =
            $",{string.Join(",", FundYVals)},";
    }

    public bool IsFund(string? yVal)
    {
        return yVal is not null &&
            FundYVals.Contains(
                yVal,
                StringComparer.Ordinal);
    }
}