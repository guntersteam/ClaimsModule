using ClaimsModule.Application.ReferenceData.Dtos;
using ClaimsModule.Application.ReferenceData.Queries.ListHandlers;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController(ISender sender) : ControllerBase
{
    [HttpGet("handlers")]
    public Task<IReadOnlyList<HandlerDto>> Handlers(CancellationToken cancellationToken) =>
        sender.Send(new ListHandlersQuery(), cancellationToken);
}
