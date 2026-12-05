using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class MeterConfiguration : IEntityTypeConfiguration<Meter>
{
    public void Configure(EntityTypeBuilder<Meter> builder)
    {
        builder.ToTable("Meters");

        builder.HasKey(m => m.Id);
        builder.Property(x => x.ConcurrencyToken).IsConcurrencyToken().HasDefaultValue(Guid.Empty);

        builder.Property(m => m.Code).IsRequired().HasMaxLength(32);
        builder.Property(m => m.MeterNumber).IsRequired().HasMaxLength(64);
        builder.Property(m => m.Address).IsRequired().HasMaxLength(300);
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(m => m.TariffCategory).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(m => m.LastReading).HasPrecision(18, 3);

        builder.HasIndex(m => m.Code).IsUnique();
        builder.HasIndex(m => m.MeterNumber).IsUnique();
        builder.HasIndex(m => new { m.ZoneId, m.Status });
        builder.HasIndex(m => m.OwnerId);

        builder.HasOne(m => m.Owner)
            .WithMany(u => u.Meters)
            .HasForeignKey(m => m.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(m => m.Zone)
            .WithMany(z => z.Meters)
            .HasForeignKey(m => m.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
