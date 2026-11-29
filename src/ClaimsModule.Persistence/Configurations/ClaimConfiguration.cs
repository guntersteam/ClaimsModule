using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

internal sealed class ClaimConfiguration : IEntityTypeConfiguration<Claim>
{
    public void Configure(EntityTypeBuilder<Claim> builder)
    {
        builder.ToTable("Claims");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("ClaimId");

        builder.Property(c => c.Number)
            .HasColumnName("ClaimNumber")
            .HasMaxLength(50)
            .IsRequired();
        builder.HasIndex(c => new { c.OrganisationId, c.Number }).IsUnique();

        builder.Property(c => c.Status).IsRequired();
        builder.HasIndex(c => new { c.OrganisationId, c.Status });
        builder.HasIndex(c => c.AssignedHandlerId);
        builder.Property(c => c.AssignedHandlerName).HasMaxLength(Claim.MaxHandlerNameLength);
        builder.Property(c => c.ReserveLimitOverride).HasDefaultValue(false);

        // PolicyReference snapshot: PolicyId (FK) plus the denormalised display fields of spec §9.1.
        builder.OwnsOne(c => c.Policy, policy =>
        {
            policy.Property(p => p.PolicyId).HasColumnName("PolicyId");
            policy.Property(p => p.PolicyNumber).HasColumnName("PolicyNumber").HasMaxLength(50);
            policy.Property(p => p.ClientName).HasColumnName("ClientName").HasMaxLength(255);
            policy.HasOne<Policy>().WithMany().HasForeignKey(p => p.PolicyId).OnDelete(DeleteBehavior.NoAction);
        });

        builder.HasOne(c => c.LossEvent)
            .WithOne()
            .HasForeignKey<LossEvent>(l => l.ClaimId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.Navigation(c => c.LossEvent).IsRequired();

        builder.HasMany(c => c.Parties).WithOne().HasForeignKey(p => p.ClaimId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Parties).HasField("_parties").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(c => c.RiskObjects).WithOne().HasForeignKey(r => r.ClaimId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.RiskObjects).HasField("_riskObjects").UsePropertyAccessMode(PropertyAccessMode.Field);

        // Decision Q4: validation issues are value objects of the claim, stored as a JSON column.
        builder.OwnsMany(c => c.ValidationIssues, issues =>
        {
            issues.ToJson("ValidationIssues");
            issues.Ignore(i => i.IsCritical);
            issues.Ignore(i => i.IsAcknowledged);
        });
        builder.Navigation(c => c.ValidationIssues).HasField("_validationIssues").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
