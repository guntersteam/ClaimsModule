using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Persistence.Conventions;
using ClaimsModule.Persistence.Idempotency;
using ClaimsModule.Persistence.Seed;
using ClaimsModule.Persistence.Sequences;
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

internal sealed class CauseOfLossCodeConfiguration : IEntityTypeConfiguration<CauseOfLossCode>
{
    public void Configure(EntityTypeBuilder<CauseOfLossCode> builder)
    {
        builder.ToTable("CauseOfLossCodes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("CauseOfLossCodeId");
        builder.Property(c => c.Code).HasMaxLength(50).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(255).IsRequired();
        builder.Property(c => c.PerilCategory).IsRequired();
        builder.HasAlternateKey(c => c.Code);

        builder.HasData(SeedData.CauseOfLossCodes());
    }
}

internal sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public const string TableName = "ClaimAuditLogs";

    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        builder.ToTable(TableName);
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasColumnName("ClaimAuditLogId");
        builder.Property(a => a.EventType).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Description).IsRequired();
        builder.Property(a => a.RelatedEntityType).HasMaxLength(255);
        builder.Property(a => a.CreatedByUserId).HasColumnName(ShadowProperties.UserCreated);

        builder.HasIndex(a => new { a.ClaimId, a.CreatedAt });
        builder.HasIndex(a => new { a.ClaimId, a.EventType, a.CreatedAt });
        builder.HasOne<Claim>().WithMany().HasForeignKey(a => a.ClaimId).OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class ClaimNumberSequenceConfiguration : IEntityTypeConfiguration<ClaimNumberSequence>
{
    public void Configure(EntityTypeBuilder<ClaimNumberSequence> builder)
    {
        builder.ToTable("ClaimNumberSequences", t => t.HasCheckConstraint("CK_ClaimNumberSequences_LastValue", "[LastValue] > 0"));
        builder.HasKey(s => new { s.OrganisationId, s.Year });
    }
}

internal sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("IdempotencyRecords");
        builder.HasKey(r => new { r.OrganisationId, r.Key });
        builder.Property(r => r.Key).HasMaxLength(200);
        builder.Property(r => r.RequestHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(r => r.ContentType).HasMaxLength(100);
        builder.HasIndex(r => new { r.OrganisationId, r.CreatedAt });
    }
}
