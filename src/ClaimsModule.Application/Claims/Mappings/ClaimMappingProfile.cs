using AutoMapper;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Domain.Auditing;

namespace ClaimsModule.Application.Claims.Mappings;

public sealed class ClaimMappingProfile : Profile
{
    public ClaimMappingProfile() =>
        CreateMap<AuditLogEntry, AuditEntryDto>()
            .ForCtorParam(nameof(AuditEntryDto.AuditLogId), o => o.MapFrom(a => a.Id));
}
