using AutoMapper;
using ClaimsModule.Domain.Auditing;

namespace ClaimsModule.Application.Claims;

public sealed class ClaimMappingProfile : Profile
{
    public ClaimMappingProfile() =>
        CreateMap<AuditLogEntry, AuditEntryDto>()
            .ForCtorParam(nameof(AuditEntryDto.AuditLogId), o => o.MapFrom(a => a.Id));
}
