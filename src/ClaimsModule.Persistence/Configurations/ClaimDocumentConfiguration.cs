using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

internal sealed class ClaimDocumentConfiguration : IEntityTypeConfiguration<ClaimDocument>
{
    public void Configure(EntityTypeBuilder<ClaimDocument> builder)
    {
        builder.ToTable("ClaimDocuments", t => t.HasCheckConstraint("CK_ClaimDocuments_FileSizeBytes", "[FileSizeBytes] > 0"));
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).HasColumnName("ClaimDocumentId");
        builder.Property(d => d.DocumentType).HasMaxLength(100).IsRequired();
        builder.Property(d => d.DocumentName).HasMaxLength(255).IsRequired();
        builder.Property(d => d.BlobPath).HasMaxLength(500).IsRequired();
        builder.Property(d => d.StorageProvider).HasMaxLength(DocumentRules.MaxStorageProviderLength).IsRequired();
        builder.Property(d => d.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(d => d.Notes).HasMaxLength(500);
        builder.HasOne<Claim>().WithMany().HasForeignKey(d => d.ClaimId).OnDelete(DeleteBehavior.NoAction);
    }
}
