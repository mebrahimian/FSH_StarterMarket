using FSH.Modules.MarketIntelligence.Domain.Insights;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FSH.Modules.MarketIntelligence.Data.Configurations;
public sealed class PortfolioPerformanceSnapshotConfiguration :
    IEntityTypeConfiguration<PortfolioPerformanceSnapshot>
{
    public void Configure(
        EntityTypeBuilder<PortfolioPerformanceSnapshot> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("PortfolioPerformanceSnapshots");

        builder.Property(x => x.CompanyId)
            .IsRequired();
        builder.Property(x => x.Symbol)
            .HasMaxLength(64)
            .IsRequired();
        builder.Property(x => x.PeriodEndDate)
            .HasMaxLength(10)
            .IsRequired();
        // Historical high periods
        builder.Property(x => x.ThreeMonthHighPeriod)
            .HasMaxLength(10);
        builder.Property(x => x.SixMonthHighPeriod)
            .HasMaxLength(10);
        builder.Property(x => x.TwelveMonthHighPeriod)
            .HasMaxLength(10);
        builder.Property(x => x.TwentyFourMonthHighPeriod)
            .HasMaxLength(10);
        builder.Property(x => x.SixtyMonthHighPeriod)
            .HasMaxLength(10);
        // Source metadata
        builder.Property(x => x.SourceValuationAsOfDate)
            .HasColumnType("date");
        builder.Property(x => x.SourceValuationUpdatedAt)
            .IsRequired();
        builder.Property(x => x.AvailableHistoryMonths)
            .IsRequired();
        builder.Property(x => x.CalculatedAt)
            .IsRequired();
        ConfigureAmounts(builder);
        ConfigurePercentages(builder);
        // Unique company / period
        builder.HasIndex(x => new
        {
            x.CompanyId,
            x.PeriodEndDate
        })
        .IsUnique();
        builder.HasIndex(x => x.PeriodEndDate);
    }
    private static void ConfigureAmounts(
        EntityTypeBuilder<PortfolioPerformanceSnapshot> builder)
    {
        builder.Property(x => x.CurrentPortfolioValue)
            .HasPrecision(28, 6);
        builder.Property(x => x.PreviousYearPortfolioValue)
            .HasPrecision(28, 6);
        builder.Property(x => x.ThreeMonthHigh)
            .HasPrecision(28, 6);
        builder.Property(x => x.SixMonthHigh)
            .HasPrecision(28, 6);
        builder.Property(x => x.TwelveMonthHigh)
            .HasPrecision(28, 6);
        builder.Property(x => x.TwentyFourMonthHigh)
            .HasPrecision(28, 6);
        builder.Property(x => x.SixtyMonthHigh)
            .HasPrecision(28, 6);
    }
    private static void ConfigurePercentages(
        EntityTypeBuilder<PortfolioPerformanceSnapshot> builder)
    {
        // Monthly YoY
        builder.Property(x => x.MonthlyYoYValueGrowthPercent)
            .HasPrecision(18, 2);
        // Rolling 3M
        builder.Property(x => x.RollingThreeMonthChangePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.PreviousYearRollingThreeMonthChangePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.ThreeMonthYoYGrowthDifference)
            .HasPrecision(18, 2);
        // Rolling 6M
        builder.Property(x => x.RollingSixMonthChangePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.PreviousYearRollingSixMonthChangePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.SixMonthYoYGrowthDifference)
            .HasPrecision(18, 2);
        // Fiscal YTD
        builder.Property(x => x.YearToDateChangePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.PreviousYearToDateChangePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.YearToDateYoYGrowthDifference)
            .HasPrecision(18, 2);
        // Historical changes
        builder.Property(x => x.ThreeMonthChangePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.SixMonthChangePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.TwelveMonthChangePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.TwentyFourMonthChangePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.SixtyMonthChangePercent)
            .HasPrecision(18, 2);
        // Distance from historical averages
        builder.Property(x => x.CurrentVsThreeMonthAveragePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.CurrentVsSixMonthAveragePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.CurrentVsTwelveMonthAveragePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.CurrentVsTwentyFourMonthAveragePercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.CurrentVsSixtyMonthAveragePercent)
            .HasPrecision(18, 2);
        // Distance from historical highs
        builder.Property(x => x.CurrentVsThreeMonthHighPercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.CurrentVsSixMonthHighPercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.CurrentVsTwelveMonthHighPercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.CurrentVsTwentyFourMonthHighPercent)
            .HasPrecision(18, 2);
        builder.Property(x => x.CurrentVsSixtyMonthHighPercent)
            .HasPrecision(18, 2);
    }
}