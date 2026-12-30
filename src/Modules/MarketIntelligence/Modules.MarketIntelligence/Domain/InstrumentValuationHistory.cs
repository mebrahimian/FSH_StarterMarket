using System.Diagnostics.CodeAnalysis;
using FSH.Framework.Core.Domain;

namespace FSH.Modules.MarketIntelligence.Domain;

[SuppressMessage(
    "CodeQuality",
    "S1144",
    Justification = "Private setters are required by EF Core materialization.")]
public sealed class InstrumentValuationHistory :
    BaseEntity<int>,
    IGlobalEntity
{
    private InstrumentValuationHistory()
    {
    }

    public InstrumentValuationHistory(
    int instrumentId,
    DateOnly observedDate,
    decimal? eps,
    decimal? pe,
    decimal? sectorPE,
    decimal? psr,
    decimal? salesPerShare)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instrumentId);

        InstrumentId = instrumentId;
        ObservedDate = observedDate;
        Eps = eps;
        PE = pe;
        SectorPE = sectorPE;
        PSR = psr;
        SalesPerShare = salesPerShare;
    }
    

    public void Update(
        decimal? eps,
        decimal? pe,
        decimal? sectorPe,
        decimal? psr,
        decimal? salesPerShare)
    {
        Eps = eps;
        PE = pe;
        SectorPE = sectorPe;
        PSR = psr;
        SalesPerShare = salesPerShare;
    }

    public int InstrumentId { get; private set; }

    public DateOnly ObservedDate { get; private set; }

    public decimal? Eps { get; private set; }

    public decimal? PE { get; private set; }

    public decimal? SectorPE { get; private set; }
    public decimal? PSR { get; private set; }
    public decimal? SalesPerShare { get; private set; }
    public decimal? NavRedemption { get; private set; }

    public decimal? NavSubscription { get; private set; }

    public TimeOnly? NavTime { get; private set; }

    public long? EtfIssuedUnits { get; private set; }

    public void UpdateEtfNav(
        decimal navRedemption,
        decimal navSubscription,
        TimeOnly navTime)
    {
        if (navRedemption <= 0m ||
            navSubscription <= 0m)
        {
            return;
        }

        if (NavTime.HasValue &&
            navTime <= NavTime.Value)
        {
            return;
        }

        NavRedemption = navRedemption;
        NavSubscription = navSubscription;
        NavTime = navTime;
    }

    public void UpdateEtfIssuedUnits(long issuedUnits)
    {
        if (issuedUnits > 0)
        {
            EtfIssuedUnits = issuedUnits;
        }
    }

    public void UpdateMarketWatch(
    decimal? eps,
    decimal? pe)
    {
        Eps = eps;
        PE = pe;
    }
}