using FSH.Modules.MarketIntelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FSH.Modules.MarketIntelligence.Data.Configurations;

public sealed class FundMonthlyIncomeConfiguration :
    IEntityTypeConfiguration<FundMonthlyIncome>
{
    public void Configure(EntityTypeBuilder<FundMonthlyIncome> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("FundMonthlyIncomes");

        builder.Property(x => x.PeriodEndDate)
            .HasMaxLength(10)
            .IsRequired();
        builder.Property(x => x.RawDescription)
            .HasMaxLength(512)
            .IsRequired();
        builder.Property(x => x.NoteReference).HasMaxLength(100);
        builder.Property(x => x.IncomeBasis).IsRequired(false);
        builder.Property(x => x.IncomeAmount).HasPrecision(28, 6);
        builder.Property(x => x.IncomeWeightPercent).HasPrecision(18, 10);
        builder.Property(x => x.TotalAssetsWeightPercent).HasPrecision(18, 10);

        builder.HasIndex(x => new
        {
            x.CompanyId,
            x.PeriodEndDate,
            x.IncomeBasis,
            x.RowSequence
        })
            .IsUnique()
            .HasFilter(null);
        builder.HasIndex(x => x.TracingNo);
        builder.HasIndex(x => x.DisclosureId);
    }
}
