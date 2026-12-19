using Domain.Models.QuestionData;
using Microsoft.EntityFrameworkCore;
using Shared.Responses;

namespace Infrastructure.Services;

public partial class QuestionDataService
{
    // The installed client joins setup, profile, and Journey by exact curriculum text.
    // Egyptian signup choices require active Atlas releases.
    private IQueryable<Question> PlayerQuestions() => EligibleQuestions(publishedOnly: true).Where(q =>
        q.Grade >= 7 && q.Grade <= 11 && q.Curriculum == PlayerJourney.NationalKey);

    public async Task<List<PlayerJourney>> GetPlayerJourneysAsync(CancellationToken ct)
    {
        var journeys = await PlayerQuestions().AsNoTracking()
            .Select(q => new { q.Grade, q.Subject, q.Unit, q.Language })
            .Distinct().OrderBy(q => q.Grade).ThenBy(q => q.Subject).ThenBy(q => q.Unit).ThenBy(q => q.Language)
            .Select(q => new PlayerJourney(PlayerJourney.DisplayName(q.Grade), q.Grade, q.Subject, q.Unit, q.Language)).ToListAsync(ct);

        // IG still uses the legacy bank. Apply the same retirement and publication rules as gameplay.
        var british = await EligibleQuestions().AsNoTracking()
            .Where(q => q.Curriculum == PlayerJourney.BritishKey && q.Grade >= 7 && q.Grade <= 12)
            .Select(q => new { q.Grade, q.Subject, q.Unit, q.Language })
            .Distinct().OrderBy(q => q.Grade).ThenBy(q => q.Subject).ThenBy(q => q.Unit).ThenBy(q => q.Language)
            .Select(q => new PlayerJourney(PlayerJourney.British, q.Grade, q.Subject, q.Unit, q.Language)).ToListAsync(ct);
        journeys.AddRange(british);
        return journeys;
    }

    public Task<List<JourneyOptionResponse>> GetJourneyCatalogueAsync(CancellationToken ct) =>
        EligibleQuestions().AsNoTracking()
            .Select(q => new { q.Curriculum, q.Grade, q.Subject, q.Unit }).Distinct()
            .OrderBy(q => q.Curriculum).ThenBy(q => q.Grade).ThenBy(q => q.Subject).ThenBy(q => q.Unit)
            .Select(q => new JourneyOptionResponse { Curriculum = q.Curriculum, Grade = q.Grade,
                Subject = q.Subject, Unit = q.Unit }).ToListAsync(ct);
}
