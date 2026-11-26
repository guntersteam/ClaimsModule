using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;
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

internal sealed class LossEventConfiguration : IEntityTypeConfiguration<LossEvent>
{
    public void Configure(EntityTypeBuilder<LossEvent> builder)
    {
        builder.ToTable("LossEvents");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).HasColumnName("LossEventId");
        builder.Property(l => l.LossDescription).IsRequired();
        builder.Property(l => l.LossLocation).HasMaxLength(500);
        builder.Property(l => l.CauseOfLossCode).HasMaxLength(50).IsRequired();
        builder.Property(l => l.PoliceReportNumber).HasMaxLength(100);
        builder.HasIndex(l => l.LossDate);

        builder.HasOne<CauseOfLossCode>()
            .WithMany()
            .HasForeignKey(l => l.CauseOfLossCode)
            .HasPrincipalKey(c => c.Code)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class ClaimPartyConfiguration : IEntityTypeConfiguration<ClaimParty>
{
    public void Configure(EntityTypeBuilder<ClaimParty> builder)
    {
        builder.ToTable("ClaimParties");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("ClaimPartyId");
        builder.Property(p => p.Role).HasColumnName("PartyRole").IsRequired();

        builder.OwnsOne(p => p.Name, name =>
        {
            name.Property(n => n.PartyType).HasColumnName("PartyType").IsRequired();
            name.Property(n => n.FirstName).HasColumnName("FirstName").HasMaxLength(255);
            name.Property(n => n.LastName).HasColumnName("LastName").HasMaxLength(255);
            name.Property(n => n.CompanyName).HasColumnName("CompanyName").HasMaxLength(255);
        });
        builder.Navigation(p => p.Name).IsRequired();

        builder.OwnsOne(p => p.Contact, contact =>
        {
            contact.Property(c => c.Email).HasColumnName("Email").HasMaxLength(255);
            contact.Property(c => c.Phone).HasColumnName("Phone").HasMaxLength(50);
        });
        builder.Navigation(p => p.Contact).IsRequired();
    }
}

internal sealed class ClaimRiskObjectConfiguration : IEntityTypeConfiguration<ClaimRiskObject>
{
    public void Configure(EntityTypeBuilder<ClaimRiskObject> builder)
    {
        builder.ToTable("ClaimRiskObjects");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("ClaimRiskObjectId");
        builder.Property(r => r.AssetType).IsRequired();
        builder.Property(r => r.AssetDescription).HasMaxLength(500).IsRequired();
        builder.Property(r => r.AssetReference).HasMaxLength(255);

        builder.HasIndex(r => r.ClaimId, "IX_ClaimRiskObjects_ClaimId");
        builder.HasIndex(r => r.ClaimId, "UX_ClaimRiskObjects_ClaimId_Primary")
            .IsUnique()
            .HasFilter("[IsPrimary] = 1 AND [IsDeleted] = 0");
    }
}
