using MDMS.Domain.Entities;
using MDMS.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);
        builder.Property(x => x.ConcurrencyToken).IsConcurrencyToken().HasDefaultValue(Guid.Empty);

        builder.Property(u => u.Code).IsRequired().HasMaxLength(32);
        builder.Property(u => u.Name).IsRequired().HasMaxLength(150);
        builder.Property(u => u.Email).IsRequired().HasMaxLength(200);
        builder.Property(u => u.PasswordHash).IsRequired().HasMaxLength(256).HasDefaultValue(string.Empty);
        builder.Property(u => u.Phone).HasMaxLength(32);
        // Preferences are updated independently so account edits cannot overwrite them.
        builder.Property(u => u.PreferredLanguage).HasMaxLength(2).Metadata
            .SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Ignore);
        builder.Property(u => u.PreferredTheme).HasMaxLength(5).Metadata
            .SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Ignore);
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(32).IsRequired();

        builder.HasIndex(u => u.Code).IsUnique();
        builder.HasIndex(u => u.Email).IsUnique();
        builder.HasIndex(u => new { u.ZoneId, u.Role, u.Status });
        builder.HasOne<MdmsIdentityRole>().WithMany().HasForeignKey(u => u.Role)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(u => u.Zone)
            .WithMany(z => z.Users)
            .HasForeignKey(u => u.ZoneId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
