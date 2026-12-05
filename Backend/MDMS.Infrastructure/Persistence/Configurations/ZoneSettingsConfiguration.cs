using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class ZoneSettingsConfiguration : IEntityTypeConfiguration<ZoneSettings>
{
    public void Configure(EntityTypeBuilder<ZoneSettings> builder)
    {
        builder.ToTable("ZoneSettings");

        builder.HasKey(s => s.Id);
        builder.Property(x => x.ConcurrencyToken).IsConcurrencyToken().HasDefaultValue(Guid.Empty);

        builder.Property(s => s.HighConsumptionThreshold).HasPrecision(18, 2);
        builder.Property(s => s.LowConsumptionThreshold).HasPrecision(18, 2);
        builder.Property(s => s.LowVoltageThreshold).HasPrecision(18, 2);
        builder.Property(s => s.HighVoltageThreshold).HasPrecision(18, 2);

        builder.HasIndex(s => s.ZoneId).IsUnique();

        builder.HasOne(s => s.Zone)
            .WithOne(z => z.Settings)
            .HasForeignKey<ZoneSettings>(s => s.ZoneId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
