using ClaimsModule.Persistence.Sequences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

internal sealed class ClaimNumberSequenceConfiguration : IEntityTypeConfiguration<ClaimNumberSequence>
{
    public void Configure(EntityTypeBuilder<ClaimNumberSequence> builder)
    {
        builder.ToTable("ClaimNumberSequences", t => t.HasCheckConstraint("CK_ClaimNumberSequences_LastValue", "[LastValue] > 0"));
        builder.HasKey(s => new { s.OrganisationId, s.Year });
    }
}
