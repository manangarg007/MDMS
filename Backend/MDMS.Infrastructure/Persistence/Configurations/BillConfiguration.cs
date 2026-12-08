using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class BillConfiguration : IEntityTypeConfiguration<Bill>
{
    public void Configure(EntityTypeBuilder<Bill> builder)
    {
        builder.ToTable("Bills");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.Code).IsRequired().HasMaxLength(32);
        builder.Property(b => b.BillingMonth).IsRequired().HasMaxLength(32);
        builder.Property(b => b.OpeningReading).HasPrecision(18, 3);
        builder.Property(b => b.ClosingReading).HasPrecision(18, 3);
        builder.Property(b => b.Units).HasPrecision(18, 3);
        builder.Property(b => b.TariffRatePerKwh).HasPrecision(18, 2);
        builder.Property(b => b.Amount).HasPrecision(18, 2);
        builder.Property(b => b.TariffBreakdownJson).HasColumnType("jsonb");
        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(32).IsRequired();

        builder.HasIndex(b => b.Code).IsUnique();
        builder.HasIndex(b => new { b.MeterId, b.BillingMonth }).IsUnique();
        builder.HasIndex(b => new { b.UserId, b.Status });

        builder.HasOne(b => b.User)
            .WithMany(u => u.Bills)
            .HasForeignKey(b => b.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.Meter)
            .WithMany(m => m.Bills)
            .HasForeignKey(b => b.MeterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.Tariff)
            .WithMany()
            .HasForeignKey(b => b.TariffId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
