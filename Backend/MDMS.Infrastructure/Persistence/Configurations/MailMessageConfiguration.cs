using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class MailMessageConfiguration : IEntityTypeConfiguration<MailMessage>
{
    public void Configure(EntityTypeBuilder<MailMessage> builder)
    {
        builder.ToTable("MailMessages");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.ToEmail).IsRequired().HasMaxLength(200);
        builder.Property(m => m.Subject).IsRequired().HasMaxLength(300);
        builder.Property(m => m.Body).IsRequired().HasMaxLength(4000);
        builder.Property(m => m.Type).IsRequired().HasMaxLength(50);
        builder.Property(m => m.ResetUrl).HasMaxLength(500);
        builder.Property(m => m.SentAtUtc).IsRequired();

        builder.HasIndex(m => m.SentAtUtc);
        builder.HasIndex(m => new { m.ToEmail, m.SentAtUtc });
    }
}
