using AutoMapper;
using ClaimsModule.Application.ReferenceData.Dtos;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;

namespace ClaimsModule.Application.ReferenceData.Mappings;

public sealed class ReferenceDataMappingProfile : Profile
{
    public ReferenceDataMappingProfile()
    {
        CreateMap<CauseOfLossCode, CauseOfLossCodeDto>();
        CreateMap<Policy, PolicyDto>()
            .ForCtorParam(nameof(PolicyDto.PolicyId), o => o.MapFrom(p => p.Id))
            .ForCtorParam(nameof(PolicyDto.EffectiveDate), o => o.MapFrom(p => p.Period.EffectiveDate))
            .ForCtorParam(nameof(PolicyDto.ExpirationDate), o => o.MapFrom(p => p.Period.ExpirationDate));
    }
}
