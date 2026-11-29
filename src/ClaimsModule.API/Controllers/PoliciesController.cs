using ClaimsModule.Application.ReferenceData.Dtos;
using ClaimsModule.Application.ReferenceData.Queries.SearchPolicies;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

[ApiController]
[Route("api/policies")]
public sealed class PoliciesController(ISender sender) : ControllerBase
{
    [HttpGet("search")]
    public Task<IReadOnlyList<PolicyDto>> Search([FromQuery] string? q, CancellationToken cancellationToken) =>
        sender.Send(new SearchPoliciesQuery(q ?? string.Empty), cancellationToken);
}
