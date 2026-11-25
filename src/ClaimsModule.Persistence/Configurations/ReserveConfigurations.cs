using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Reserves;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

internal sealed class ReserveComponentConfiguration : IEntityTypeConfiguration<ReserveComponent>
{
    public void Configure(EntityTypeBuilder<ReserveComponent> builder)
    {
        builder.ToTable("ClaimReserveComponents");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("ReserveComponentId");
        builder.Property(c => c.Component).IsRequired();
        builder.Property(c => c.Status).IsRequired();

        builder.HasIndex(c => new { c.ClaimId, c.Component }).IsUnique();
        builder.HasOne<Claim>().WithMany().HasForeignKey(c => c.ClaimId).OnDelete(DeleteBehavior.NoAction);

        builder.HasMany(c => c.Transactions).WithOne().HasForeignKey(t => t.ReserveComponentId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Transactions).HasField("_transactions").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ReserveTransactionConfiguration : IEntityTypeConfiguration<ReserveTransaction>
{
    public void Configure(EntityTypeBuilder<ReserveTransaction> builder)
    {
        builder.ToTable("ReserveHistory", t => t.HasCheckConstraint("CK_ReserveHistory_ChangeSequence", "[ChangeSequence] > 0"));
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("ReserveHistoryId");
        builder.Property(t => t.TransactionType).IsRequired();
        builder.Property(t => t.RequiredAuthority).IsRequired();
        builder.Property(t => t.ApprovalStatus).IsRequired();
        builder.Property(t => t.PostingStatus).IsRequired();
        builder.Property(t => t.ChangeReason).HasMaxLength(500).IsRequired();
        builder.Property(t => t.PostingJobId).HasMaxLength(50);
        builder.Property(t => t.IdempotencyKey)
            .HasMaxLength(200)
            .IsRequired();

        builder.HasIndex(t => t.IdempotencyKey).IsUnique();
        builder.HasIndex(t => new { t.ReserveComponentId, t.ChangeSequence }).IsUnique();
        builder.HasIndex(t => new { t.ClaimId, t.ApprovalStatus });

        // ClaimId is denormalised for query convenience (spec §9.6); consistency is owned by the aggregate.
        builder.HasOne<Claim>().WithMany().HasForeignKey(t => t.ClaimId).OnDelete(DeleteBehavior.NoAction);
    }
}
