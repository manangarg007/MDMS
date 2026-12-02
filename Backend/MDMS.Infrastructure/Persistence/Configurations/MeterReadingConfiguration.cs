using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class MeterReadingConfiguration : IEntityTypeConfiguration<MeterReading>
{
    public void Configure(EntityTypeBuilder<MeterReading> builder)
    {
        builder.ToTable("MeterReadings");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.ReadingValue).HasPrecision(18, 3);
        builder.Property(r => r.Consumption).HasPrecision(18, 3);
        builder.Property(r => r.Source).IsRequired().HasMaxLength(64);
        builder.Property(r => r.Notes).HasMaxLength(500);

        builder.HasIndex(r => new { r.MeterId, r.ReadingTimestampUtc });

        builder.HasOne(r => r.Meter)
            .WithMany(m => m.Readings)
            .HasForeignKey(r => r.MeterId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
