using FSH.Framework.Core.Domain;

namespace FSH.Modules.MarketIntelligence.Domain;

public sealed class FundMonthlyIncome : BaseEntity<Guid>, IGlobalEntity
{
    private FundMonthlyIncome()
    {
    }

    public FundMonthlyIncome(
        int companyId,
        Guid disclosureId,
        long tracingNo,
        string periodEndDate,
        DateTime? publishDateTime,
        int rowSequence,
        string rawDescription,
        string? noteReference,
        decimal incomeAmount,
        decimal? incomeWeightPercent,
        decimal? totalAssetsWeightPercent,
        int? incomeBasis = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(companyId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tracingNo);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rowSequence);
        ArgumentException.ThrowIfNullOrWhiteSpace(periodEndDate);
        ArgumentException.ThrowIfNullOrWhiteSpace(rawDescription);
        if (disclosureId == Guid.Empty)
        {
            throw new ArgumentException("Disclosure ID must not be empty.", nameof(disclosureId));
        }
        if (incomeBasis.HasValue && incomeBasis.Value is not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(nameof(incomeBasis));
        }

        IncomeBasis = incomeBasis;
        CompanyId = companyId;
        DisclosureId = disclosureId;
        TracingNo = tracingNo;
        PeriodEndDate = periodEndDate;
        PublishDateTime = publishDateTime;
        RowSequence = rowSequence;
        RawDescription = rawDescription;
        NoteReference = noteReference;
        IncomeAmount = incomeAmount;
        IncomeWeightPercent = incomeWeightPercent;
        TotalAssetsWeightPercent = totalAssetsWeightPercent;
        ParsedAt = DateTime.UtcNow;
    }

    public int CompanyId { get; private set; }
    public Guid DisclosureId { get; private set; }
    public long TracingNo { get; private set; }
    public string PeriodEndDate { get; private set; } = string.Empty;
    public DateTime? PublishDateTime { get; private set; }
    public int RowSequence { get; private set; }
    public string RawDescription { get; private set; } = string.Empty;
    public string? NoteReference { get; private set; }

    // Monthly reported income, in million rials (not cumulative).
    // 1 = Monthly, 2 = Cumulative, null = Unknown.
    public int? IncomeBasis { get; private set; }

    // Reported income in million rials, according to IncomeBasis.
    public decimal IncomeAmount { get; private set; }

    // Percentage points, e.g. 98.12 for 98.12%; null means not reported.
    public decimal? IncomeWeightPercent { get; private set; }
    public decimal? TotalAssetsWeightPercent { get; private set; }
    public DateTime ParsedAt { get; private set; }
}
