using FSH.Framework.Core.Domain;
using System;

namespace FSH.Modules.MarketIntelligence.Domain;

public sealed class TsetmcInstrument
    : BaseEntity<int>, IGlobalEntity
{
    public string InsCode { get; set; } = default!;

    public string Isin { get; set; } = default!;

    public string Symbol { get; set; } = default!;
    public string NormalizedSymbol { get; set; } = default!;
    public string Name { get; set; } = default!;

    public string YVal { get; set; } = default!;

    public long? TotalShares { get; set; }

    public long? EtfIssuedUnits { get; set; }

    public DateOnly? EtfUnitDate { get; set; }

    public int? Flow { get; set; }

    public string? FlowTitle { get; set; }

    public string? MarketGroupCode { get; set; }

    public string? MarketGroupTitle { get; set; }

    public string? InstrumentDescription { get; set; }

    public string? SectorCode { get; set; }

    public string? SectorName { get; set; }

    public decimal? NavRedemption { get; set; }

    public decimal? NavSubscription { get; set; }

    public DateOnly? NavDate { get; set; }

    public TimeOnly? NavTime { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }
}
