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
