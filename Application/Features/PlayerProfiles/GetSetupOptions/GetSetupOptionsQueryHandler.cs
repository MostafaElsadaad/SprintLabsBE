using Application.Features.PlayerProfiles.Common;
using Domain.Repositories;
using Domain.Services;
using Shared.Responses;
using MediatR;

namespace Application.Features.PlayerProfiles.GetSetupOptions;

public class GetSetupOptionsQueryHandler(IQuestionDataService questions, IPlayerRepository players)
    : IRequestHandler<GetSetupOptionsQuery, GetSetupOptionsResponse>
{
    public async Task<GetSetupOptionsResponse> Handle(GetSetupOptionsQuery request, CancellationToken cancellationToken)
    {
        // Settings also uses this endpoint. A completed legacy profile can keep using
        // its own curriculum, but cannot grant that choice to another account.
        var player = await players.GetByUserIdAsync(request.UserId);
        if (player != null && !PlayerSetupPolicy.Map(player, false).RequiresSetup &&
            PlayerJourney.CurrentLabel(player.Curriculum) is not (PlayerJourney.National or PlayerJourney.Baccalaureate))
        {
            var catalogue = await questions.GetJourneyCatalogueAsync(cancellationToken);
            var grades = catalogue.Where(x => x.Curriculum == PlayerJourney.StoredCurriculum(player.Curriculum) && x.Grade is >= 7 and <= 12)
                .Select(x => x.Grade).Append(player.Grade!.Value).Distinct().Order().ToArray();
            return new GetSetupOptionsResponse
            {
                Grades = grades,
                EducationOptions = [new() { Curriculum = PlayerJourney.CurrentLabel(player.Curriculum)!, Language = player.Language!, Grades = grades }]
            };
        }

        var journeys = await questions.GetPlayerJourneysAsync(cancellationToken);
        return new GetSetupOptionsResponse
        {
            Grades = journeys.Select(x => x.Grade).Distinct().Order().ToArray(),
            EducationOptions = journeys.GroupBy(x => (x.Curriculum, x.Language))
                .OrderBy(g => g.Key.Curriculum).ThenBy(g => g.Key.Language)
                .Select(g => new EducationOptionDto
                {
                    Curriculum = g.Key.Curriculum,
                    Language = g.Key.Language,
                    // Unity chooses the academic language per curriculum, independently of the grade.
                    Grades = journeys.Where(x => x.Curriculum == g.Key.Curriculum).Select(x => x.Grade).Distinct().ToArray()
                }).ToList()
        };
    }
}
