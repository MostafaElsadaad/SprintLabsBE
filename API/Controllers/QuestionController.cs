using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

using Shared.Enums;
using Shared.Exceptions;
using Shared.Responses;
using System.Net;

using Domain.Services;
using MediatR;
using Application.Features.Accounts.GoogleAuthenticate;
using Asp.Versioning;
using Application.Features.Questions;
using Shared.Requests.QuestionData;

namespace API.Controllers
{
    [Route("api/v{version:apiVersion}/[controller]")]
    [ApiController]
    [ApiVersion("1.0")]
    public class QuestionController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly string? _matchServerAddress;

        public QuestionController(IMediator mediator, IConfiguration configuration)
        {
            _mediator = mediator;
            _matchServerAddress = configuration["Questions:MatchServerAddress"];
        }


        [HttpGet("journeys"), AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Journeys(CancellationToken ct)
        {
            var options = await _mediator.Send(new Application.Features.Questions.GetJourneyCatalogue.GetJourneyCatalogueQuery
            {
                UserId = long.TryParse(User.FindFirst("userId")?.Value, out var id) ? id : null
            }, ct);
            return Ok(new BaseResponse<List<JourneyOptionResponse>>(options, ErrorMessage.Success, HttpStatusCode.OK, ErrorCode.Success));
        }

        [HttpGet, AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetQuestions([FromQuery] QuestionBankFilter filter, int? assignment, CancellationToken ct)
        {
            if (Request.Query.ContainsKey(nameof(assignment)) && !assignment.HasValue)
                throw new GenericException(ErrorCode.Failure, "Assignment must be omitted.", HttpStatusCode.BadRequest);
            GetQuestionsQuery getQuestionsQuery = new GetQuestionsQuery
            {
                Grade = filter.Grade,
                Assignment = assignment,
                Filter = filter,
                // The installed server uses the same public route as the content browser.
                // Nginx overwrites this header. It is a pack-size hint, never authorization.
                MatchPack = !string.IsNullOrWhiteSpace(_matchServerAddress) &&
                    Request.Headers["X-Real-IP"].ToString() == _matchServerAddress &&
                    filter is { Count: null, Lesson: null, Unit: not null, Curriculum: not null, Subject: not null }
            };

            var questions = await _mediator.Send(getQuestionsQuery, ct);
            return Ok(new BaseResponse<GetQuestionsDto>(
                data: questions,
                statusCode: HttpStatusCode.OK,
                errorCode: ErrorCode.Success,
                message: ErrorMessage.Success));
        }

        [HttpPut]
        [Authorize]
        public async Task<IActionResult> UpsertQuestions([FromBody] UpsertQuestionsCommand command)
        {
            var result = await _mediator.Send(command);

            return Ok(new BaseResponse<GetQuestionsDto>(
                data: result,
                statusCode: HttpStatusCode.OK,
                errorCode: ErrorCode.Success,
                message: ErrorMessage.Success));
        }

    }
}
