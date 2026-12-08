using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class MeterCommandConfiguration : IEntityTypeConfiguration<MeterCommand>
{
    public void Configure(EntityTypeBuilder<MeterCommand> builder)
    {
        builder.ToTable("MeterCommands");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.CommandType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(c => c.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(c => c.AttemptCount).IsRequired();
        builder.Property(c => c.ResultPayload).HasMaxLength(4000);
        builder.Property(c => c.ErrorMessage).HasMaxLength(1000);

        builder.HasIndex(c => new { c.BulkCommandRequestId, c.Status });
        builder.HasIndex(c => new { c.BulkCommandRequestId, c.MeterId }).IsUnique();
        builder.HasIndex(c => c.MeterId);

        builder.HasOne(c => c.BulkCommandRequest)
            .WithMany(r => r.MeterCommands)
            .HasForeignKey(c => c.BulkCommandRequestId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.Meter)
            .WithMany()
            .HasForeignKey(c => c.MeterId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
