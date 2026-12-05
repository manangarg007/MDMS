using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class ZoneConfiguration : IEntityTypeConfiguration<Zone>
{
    public void Configure(EntityTypeBuilder<Zone> builder)
    {
        builder.ToTable("Zones");

        builder.HasKey(z => z.Id);
        builder.Property(x => x.ConcurrencyToken).IsConcurrencyToken().HasDefaultValue(Guid.Empty);

        builder.Property(z => z.Code).IsRequired().HasMaxLength(32);
        builder.Property(z => z.Name).IsRequired().HasMaxLength(150);
        builder.Property(z => z.Location).IsRequired().HasMaxLength(200);
        builder.Property(z => z.Pincode).IsRequired().HasMaxLength(16);
        builder.Property(z => z.Description).IsRequired().HasMaxLength(500);
        builder.Property(z => z.Status).HasConversion<string>().HasMaxLength(32).IsRequired();

        builder.HasIndex(z => z.Code).IsUnique();
        builder.HasIndex(z => z.Name);

        builder.HasOne(z => z.Admin)
            .WithMany(u => u.AdministeredZones)
            .HasForeignKey(z => z.AdminId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
