using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("PaymentTransactions");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.IdempotencyKey).IsRequired();
        builder.Property(p => p.ReferenceNumber).IsRequired().HasMaxLength(64);
        builder.Property(p => p.GatewayOrderId).HasMaxLength(64);
        builder.Property(p => p.GatewayPaymentId).HasMaxLength(64);
        builder.Property(p => p.BillAmount).HasPrecision(18, 2);
        builder.Property(p => p.LateFee).HasPrecision(18, 2);
        builder.Property(p => p.Amount).HasPrecision(18, 2);
        builder.Property(p => p.MethodLabel).IsRequired().HasMaxLength(32);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(p => p.FailureReason).HasMaxLength(250);

        builder.HasIndex(p => p.ReferenceNumber).IsUnique();
        builder.HasIndex(p => p.IdempotencyKey).IsUnique();
        builder.HasIndex(p => p.GatewayOrderId).IsUnique().HasFilter("\"GatewayOrderId\" IS NOT NULL");
        builder.HasIndex(p => p.GatewayPaymentId).IsUnique().HasFilter("\"GatewayPaymentId\" IS NOT NULL");
        builder.HasIndex(p => new { p.BillId, p.ProcessedAtUtc });
        builder.HasIndex(p => p.BillId, "IX_PaymentTransactions_BillId_Succeeded")
            .IsUnique()
            .HasDatabaseName("IX_PaymentTransactions_BillId_Succeeded")
            .HasFilter("\"Status\" = 'Succeeded'");
        builder.HasIndex(p => p.BillId, "IX_PaymentTransactions_BillId_Pending")
            .IsUnique()
            .HasDatabaseName("IX_PaymentTransactions_BillId_Pending")
            .HasFilter("\"Status\" = 'Pending'");
        builder.HasIndex(p => p.UserId);

        builder.HasOne(p => p.Bill)
            .WithMany(b => b.PaymentTransactions)
            .HasForeignKey(p => p.BillId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.User)
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
