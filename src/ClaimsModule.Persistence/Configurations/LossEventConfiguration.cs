using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.ReferenceData;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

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
