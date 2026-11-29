using ClaimsModule.Domain.Policies;
using ClaimsModule.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

internal sealed class PolicyConfiguration : IEntityTypeConfiguration<Policy>
{
    public void Configure(EntityTypeBuilder<Policy> builder)
    {
        builder.ToTable("Policies", t => t.HasCheckConstraint("CK_Policies_Period", "[ExpirationDate] >= [EffectiveDate]"));
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("PolicyId");
        builder.Property(p => p.PolicyNumber).HasMaxLength(50).IsRequired();
        builder.Property(p => p.ClientName).HasMaxLength(255).IsRequired();
        builder.Property(p => p.Status).IsRequired();
        builder.PrimitiveCollection(p => p.CoverageTypes).IsRequired();
        builder.HasIndex(p => new { p.OrganisationId, p.PolicyNumber }).IsUnique();

        builder.OwnsOne(p => p.Period, period =>
        {
            period.Property(x => x.EffectiveDate).HasColumnName("EffectiveDate");
            period.Property(x => x.ExpirationDate).HasColumnName("ExpirationDate");
            period.HasData(SeedData.PolicyPeriods());
        });
        builder.Navigation(p => p.Period).IsRequired();

        builder.HasData(SeedData.Policies());
    }
}
