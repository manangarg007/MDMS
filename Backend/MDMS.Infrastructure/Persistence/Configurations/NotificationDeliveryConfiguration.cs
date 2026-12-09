using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.ToTable("NotificationDeliveries");
        builder.HasKey(delivery => delivery.Id);
        builder.Property(delivery => delivery.Channel).IsRequired().HasMaxLength(16);
        builder.Property(delivery => delivery.Recipient).IsRequired().HasMaxLength(320);
        builder.Property(delivery => delivery.Body).IsRequired().HasMaxLength(2000);
        builder.HasIndex(delivery => new { delivery.NotificationId, delivery.Channel }).IsUnique();
    }
}
