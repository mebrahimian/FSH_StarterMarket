using FSH.Modules.MarketIntelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FSH.Modules.MarketIntelligence.Data.Configurations;

public sealed class TsetmcInstrumentConfiguration
    : IEntityTypeConfiguration<TsetmcInstrument>
{
    public void Configure(EntityTypeBuilder<TsetmcInstrument> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("TsetmcInstruments", "dbo");

        builder.Property(x => x.InsCode)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.Isin)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.Symbol)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.NormalizedSymbol)
            .HasMaxLength(128)
            .IsRequired();           

        builder.Property(x => x.Name)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.YVal)
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(x => x.FlowTitle)
            .HasMaxLength(128);

        builder.Property(x => x.MarketGroupCode)
            .HasMaxLength(16);

        builder.Property(x => x.MarketGroupTitle)
            .HasMaxLength(256);

        builder.Property(x => x.InstrumentDescription)
            .HasMaxLength(512);

        builder.Property(x => x.SectorCode)
            .HasMaxLength(16);

        builder.Property(x => x.SectorName)
            .HasMaxLength(256);

        builder.Property(x => x.NavRedemption)
            .HasPrecision(20, 6);

        builder.Property(x => x.NavSubscription)
            .HasPrecision(20, 6);

        builder.Property(x => x.NavDate)
            .HasColumnType("date");

        builder.Property(x => x.NavTime)
            .HasColumnType("time(0)");

        builder.HasIndex(x => x.InsCode)
            .IsUnique();

        builder.HasIndex(x => x.Isin);

        builder.HasIndex(x => x.Symbol);
        builder.HasIndex(x => x.NormalizedSymbol);
    }
}