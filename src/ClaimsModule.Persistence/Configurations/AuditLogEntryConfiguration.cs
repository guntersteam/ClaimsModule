using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Persistence.Conventions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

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
