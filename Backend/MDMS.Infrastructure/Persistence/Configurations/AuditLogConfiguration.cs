using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Code).IsRequired().HasMaxLength(32);
        builder.Property(l => l.UserName).IsRequired().HasMaxLength(150);
        builder.Property(l => l.Action).IsRequired().HasMaxLength(100);
        builder.Property(l => l.Resource).IsRequired().HasMaxLength(100);
        builder.Property(l => l.ResourceId).HasMaxLength(64);
        builder.Property(l => l.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(l => l.Details).HasMaxLength(1000);

        builder.HasIndex(l => l.Code).IsUnique();
        builder.HasIndex(l => l.TimestampUtc);
        builder.HasIndex(l => new { l.UserId, l.Status });

        builder.HasOne(l => l.User)
            .WithMany(u => u.AuditLogs)
            .HasForeignKey(l => l.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
