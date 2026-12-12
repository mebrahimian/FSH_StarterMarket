using FSH.Modules.MarketIntelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FSH.Modules.MarketIntelligence.Data.Configurations;

public sealed class PortfolioOwnershipMonthlySnapshotConfiguration :
    IEntityTypeConfiguration<PortfolioOwnershipMonthlySnapshot>
{
    public void Configure(
        EntityTypeBuilder<PortfolioOwnershipMonthlySnapshot> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(
            "PortfolioOwnershipMonthlySnapshots",
            "marketintelligence");

        builder.HasKey(x => x.Id);

        // Reporting periods

        builder.Property(x => x.PeriodEndDate)
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(x => x.PreviousPeriodEndDate)
            .HasMaxLength(10);

        builder.Property(x => x.PreviousYearPeriodEndDate)
            .HasMaxLength(10);

        // Holding quantities

        builder.Property(x => x.CurrentQuantity)
            .HasPrecision(28, 6);

        builder.Property(x => x.PreviousQuantity)
            .HasPrecision(28, 6);

        builder.Property(x => x.PreviousYearQuantity)
            .HasPrecision(28, 6);

        // Registered and unregistered capital
        builder.Property(x => x.CurrentRegisteredCapitalMillionRial)
            .HasPrecision(28, 6);

        builder.Property(x => x.CurrentUnregisteredCapitalMillionRial)
            .HasPrecision(28, 6);

        // Ownership percentages

        builder.Property(x => x.CurrentOwnershipPercent)
            .HasPrecision(19, 10);

        builder.Property(x => x.PreviousOwnershipPercent)
            .HasPrecision(19, 10);

        builder.Property(x => x.PreviousYearOwnershipPercent)
            .HasPrecision(19, 10);

        // Historical market values

        builder.Property(x => x.CurrentMarketValue)
            .HasPrecision(28, 6);

        builder.Property(x => x.PreviousMarketValue)
            .HasPrecision(28, 6);

        builder.Property(x => x.PreviousYearMarketValue)
            .HasPrecision(28, 6);

        // Raw quantity changes

        builder.Property(x => x.MonthlyRawQuantityChange)
            .HasPrecision(28, 6);

        builder.Property(x => x.AnnualRawQuantityChange)
            .HasPrecision(28, 6);

        builder.Property(x => x.MonthlyRawChangePercent)
            .HasPrecision(28, 8);

        builder.Property(x => x.AnnualRawChangePercent)
            .HasPrecision(28, 8);

        // Capital adjustment factors

        builder.Property(x => x.MonthlyAdjustmentFactor)
            .HasPrecision(28, 12);

        builder.Property(x => x.AnnualAdjustmentFactor)
            .HasPrecision(28, 12);

        // Adjusted quantities

        builder.Property(x => x.PreviousAdjustedQuantity)
            .HasPrecision(28, 6);

        builder.Property(x => x.PreviousYearAdjustedQuantity)
            .HasPrecision(28, 6);

        // Adjusted prices

        builder.Property(x => x.PreviousAdjustedPrice)
            .HasPrecision(28, 6);

        builder.Property(x => x.PreviousYearAdjustedPrice)
            .HasPrecision(28, 6);

        // Adjusted quantity changes

        builder.Property(x => x.MonthlyAdjustedQuantityChange)
            .HasPrecision(28, 6);

        builder.Property(x => x.AnnualAdjustedQuantityChange)
            .HasPrecision(28, 6);

        builder.Property(x => x.MonthlyAdjustedChangePercent)
            .HasPrecision(28, 8);

        builder.Property(x => x.AnnualAdjustedChangePercent)
            .HasPrecision(28, 8);

        // Ownership percentage point changes

        builder.Property(x => x.MonthlyOwnershipPercentChange)
            .HasPrecision(19, 10);

        builder.Property(x => x.AnnualOwnershipPercentChange)
            .HasPrecision(19, 10);

        // Enum mappings

        builder.Property(x => x.MovementType)
            .HasConversion<int>();

        builder.Property(x => x.Continuity)
            .HasConversion<int>();

        builder.Property(x => x.MonthlyAdjustmentStatus)
            .HasConversion<int>();

        builder.Property(x => x.AnnualAdjustmentStatus)
            .HasConversion<int>();

        // Holding asset relationship

        builder.HasOne<PortfolioHoldingAsset>()
            .WithMany()
            .HasForeignKey(x => x.HoldingAssetId)
            .OnDelete(DeleteBehavior.Restrict);

        // Unique monthly snapshot
        // Parent company portfolio analysis

        builder.HasIndex(x => new
        {
            x.ParentCompanyId,
            x.PeriodEndDate,
            x.HoldingAssetId
        })
        .IsUnique();

        // Market-wide monthly ownership radar

        builder.HasIndex(x => new
        {
            x.PeriodEndDate,
            x.HoldingAssetId,
            x.ParentCompanyId
        });

        // Reverse ownership and historical analysis

        builder.HasIndex(x => new
        {
            x.HoldingAssetId,
            x.PeriodEndDate,
            x.ParentCompanyId
        });
    }
}
