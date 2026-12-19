using Domain.Services;
using MediatR;
using Shared.Responses;
namespace Application.Features.Questions.GetJourneyCatalogue;
public sealed class GetJourneyCatalogueQueryHandler(IQuestionDataService service, IUserService users)
    : IRequestHandler<GetJourneyCatalogueQuery, List<JourneyOptionResponse>>
{
    public async Task<List<JourneyOptionResponse>> Handle(GetJourneyCatalogueQuery request, CancellationToken ct)
    {
        var catalogue = await service.GetJourneyCatalogueAsync(ct);
        // Hosts must submit the original bank keys to the dashboard live-game APIs.
        if (request.UserId is long id && await users.GetCurrentUser(id) is { } user &&
            (user.IsPlatformAdmin || user.IsTeacherAccount))
            return catalogue;

        // The installed game and dedicated server read this list anonymously. Keep legacy
        // Journeys intact. Only the authenticated setup endpoint decides who may select them.
        foreach (var row in catalogue)
            if (row.Curriculum == PlayerJourney.BritishKey)
                row.Curriculum = PlayerJourney.British;

        var journeys = await service.GetPlayerJourneysAsync(ct);
        // IG was already relabelled in the shared catalogue above.
        catalogue.AddRange(journeys.Where(x => x.Curriculum != PlayerJourney.British)
            .DistinctBy(x => (x.Curriculum, x.Grade, x.Subject, x.Unit))
            .Select(x => new JourneyOptionResponse
            {
                Curriculum = x.Curriculum, Grade = x.Grade, Subject = x.Subject, Unit = x.Unit
            }));
        return catalogue;
    }
}
