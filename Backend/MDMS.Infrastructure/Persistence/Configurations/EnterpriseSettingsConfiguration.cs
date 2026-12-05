using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence.Configurations;

public sealed class EnterpriseSettingsConfiguration : IEntityTypeConfiguration<EnterpriseSettings>
{
    public void Configure(EntityTypeBuilder<EnterpriseSettings> builder)
    {
        builder.ToTable("EnterpriseSettings");

        builder.HasKey(s => s.Id);
        builder.Property(x => x.ConcurrencyToken).IsConcurrencyToken().HasDefaultValue(Guid.Empty);

        builder.Property(s => s.Timezone).IsRequired().HasMaxLength(64);
        builder.Property(s => s.DefaultLanguage).IsRequired().HasMaxLength(16);
        builder.Property(s => s.Currency).IsRequired().HasMaxLength(8);
    }
}
