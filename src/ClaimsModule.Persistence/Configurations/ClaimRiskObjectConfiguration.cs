using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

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
