using Domain.Models.QuestionData;
using Microsoft.EntityFrameworkCore;
using Shared.Responses;

namespace Infrastructure.Services;

public partial class QuestionDataService
{
    // The installed client joins setup, profile, and Journey by exact curriculum text.
    // Only activated Atlas questions can introduce new choices on player surfaces.
    private IQueryable<Question> PlayerQuestions() => EligibleQuestions(publishedOnly: true).Where(q =>
        q.Grade >= 7 && q.Grade <= 11 && q.Curriculum == PlayerJourney.NationalKey);

    public Task<List<PlayerJourney>> GetPlayerJourneysAsync(CancellationToken ct) =>
        PlayerQuestions().AsNoTracking()
            .Select(q => new { q.Grade, q.Subject, q.Unit, q.Language })
            .Distinct().OrderBy(q => q.Grade).ThenBy(q => q.Subject).ThenBy(q => q.Unit).ThenBy(q => q.Language)
            .Select(q => new PlayerJourney(PlayerJourney.DisplayName(q.Grade), q.Grade, q.Subject, q.Unit, q.Language)).ToListAsync(ct);

    public Task<List<JourneyOptionResponse>> GetJourneyCatalogueAsync(CancellationToken ct) =>
        EligibleQuestions().AsNoTracking()
            .Select(q => new { q.Curriculum, q.Grade, q.Subject, q.Unit }).Distinct()
            .OrderBy(q => q.Curriculum).ThenBy(q => q.Grade).ThenBy(q => q.Subject).ThenBy(q => q.Unit)
            .Select(q => new JourneyOptionResponse { Curriculum = q.Curriculum, Grade = q.Grade,
                Subject = q.Subject, Unit = q.Unit }).ToListAsync(ct);
}
