using Domain.Models;
using MediatR;
using Shared.Requests.QuestionData;
using Shared.Responses;

namespace Application.Features.CommunityDashboard.LibraryQuestions;

public class LibraryQuestionsQuery : IRequest<ProgressionPage<QuestionDataRequest>>
{
    public long UserId { get; set; }
    public QuestionBankFilter Filter { get; set; } = new();
}
