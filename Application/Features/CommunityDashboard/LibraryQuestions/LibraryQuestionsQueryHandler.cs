using Application.Features.LiveGames.Common;
using Domain.Services;
using MediatR;
using Shared.Requests.QuestionData;
using Shared.Responses;

namespace Application.Features.CommunityDashboard.LibraryQuestions;

public class LibraryQuestionsQueryHandler(LiveGameAuthorization access, IQuestionDataService questions)
    : IRequestHandler<LibraryQuestionsQuery, ProgressionPage<QuestionDataRequest>>
{
    public async Task<ProgressionPage<QuestionDataRequest>> Handle(LibraryQuestionsQuery request, CancellationToken ct)
    {
        await access.EnsureHostAsync(request.UserId, ct);
        return await questions.GetBankAsync(request.Filter, ct);
    }
}
