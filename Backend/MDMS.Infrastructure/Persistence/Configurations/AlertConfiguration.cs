using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    internal const string OpenRuleIndex = "IX_Alerts_MeterId_RuleType_Open";

    public void Configure(EntityTypeBuilder<Alert> builder)
    {
        builder.ToTable("Alerts");

        builder.HasKey(a => a.Id);
        builder.Property(x => x.ConcurrencyToken).IsConcurrencyToken().HasDefaultValue(Guid.Empty);

        builder.Property(a => a.Code).IsRequired().HasMaxLength(32);
        builder.Property(a => a.Title).IsRequired().HasMaxLength(200);
        builder.Property(a => a.Message).IsRequired().HasMaxLength(1000);
        builder.Property(a => a.Severity).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(a => a.RuleType).HasConversion<string>().HasMaxLength(32);
        builder.Property(a => a.Note).HasMaxLength(1000);

        builder.HasIndex(a => a.Code).IsUnique();
        builder.HasIndex(a => a.MeterId);
        builder.HasIndex(a => new { a.ZoneId, a.Status, a.Severity });
        builder.HasIndex(a => new { a.MeterId, a.RuleType })
            .HasDatabaseName(OpenRuleIndex)
            .IsUnique()
            .HasFilter("\"MeterId\" IS NOT NULL AND \"RuleType\" IS NOT NULL AND \"Status\" IN ('Open', 'Acknowledged')");

        builder.HasOne(a => a.Zone)
            .WithMany(z => z.Alerts)
            .HasForeignKey(a => a.ZoneId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.Meter)
            .WithMany(m => m.Alerts)
            .HasForeignKey(a => a.MeterId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
