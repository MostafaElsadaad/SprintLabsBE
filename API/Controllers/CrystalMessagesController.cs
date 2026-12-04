using System.Net;
using Application.Features.CrystalMessages.DeleteCrystalMessage;
using Application.Features.CrystalMessages.GetCrystalMessages;
using Application.Features.CrystalMessages.SaveCrystalMessage;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.Enums;
using Shared.Responses;

namespace API.Controllers;

[ApiController, ApiVersion("1.0")]
public sealed class CrystalMessagesController(IMediator mediator) : ControllerBase
{
    private long? UserId => long.TryParse(User.FindFirst("userId")?.Value, out var id) && id > 0 ? id : null;

    [HttpGet("api/v{version:apiVersion}/crystal-messages"), AllowAnonymous]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Success(await mediator.Send(new GetCrystalMessagesQuery(), cancellationToken));

    [HttpPost("api/v{version:apiVersion}/admin/crystal-messages"), Authorize, RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Create(SaveCrystalMessageRequest message, CancellationToken cancellationToken)
    {
        if (UserId is not long userId) return Unauthorized();
        return Success(await mediator.Send(new SaveCrystalMessageCommand(userId, null, message), cancellationToken));
    }

    [HttpPut("api/v{version:apiVersion}/admin/crystal-messages/{id:long}"), Authorize, RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Update(long id, SaveCrystalMessageRequest message, CancellationToken cancellationToken)
    {
        if (UserId is not long userId) return Unauthorized();
        return Success(await mediator.Send(new SaveCrystalMessageCommand(userId, id, message), cancellationToken));
    }

    [HttpDelete("api/v{version:apiVersion}/admin/crystal-messages/{id:long}"), Authorize]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        if (UserId is not long userId) return Unauthorized();
        await mediator.Send(new DeleteCrystalMessageCommand(userId, id), cancellationToken);
        return Success(id);
    }

    private IActionResult Success<T>(T data) =>
        Ok(new BaseResponse<T>(data, ErrorMessage.Success, HttpStatusCode.OK, ErrorCode.Success));
}
