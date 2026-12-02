using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class BillDayConfiguration : IEntityTypeConfiguration<BillDay>
{
    public void Configure(EntityTypeBuilder<BillDay> builder)
    {
        builder.ToTable("BillDays");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Reading).HasPrecision(18, 3);
        builder.Property(d => d.Consumption).HasPrecision(18, 3);
        builder.Property(d => d.Cost).HasPrecision(18, 2);

        builder.HasIndex(d => new { d.BillId, d.Date }).IsUnique();

        builder.HasOne(d => d.Bill)
            .WithMany(b => b.DailyBreakdowns)
            .HasForeignKey(d => d.BillId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
