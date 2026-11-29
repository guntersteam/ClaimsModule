using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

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
