using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class BulkCommandRequestConfiguration : IEntityTypeConfiguration<BulkCommandRequest>
{
    public void Configure(EntityTypeBuilder<BulkCommandRequest> builder)
    {
        builder.ToTable("BulkCommandRequests");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.CommandType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(r => r.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(r => r.TotalCount).IsRequired();
        builder.Property(r => r.SucceededCount).IsRequired();
        builder.Property(r => r.FailedCount).IsRequired();
        builder.Property(r => r.ErrorMessage).HasMaxLength(1000);

        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => new { r.ZoneId, r.CreatedAtUtc });
        builder.HasIndex(r => r.RequestedByUserId);

        builder.HasOne(r => r.RequestedByUser)
            .WithMany()
            .HasForeignKey(r => r.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Zone)
            .WithMany()
            .HasForeignKey(r => r.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
