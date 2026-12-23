namespace Shared.Responses;

public sealed record PlayerJourney(string Curriculum, int Grade, string Subject, int Unit, string Language)
{
    public const string National = "Egyptian National";
    public const string PreviousNational = "Egyptian National Curriculum";
    public const string NationalKey = "Eg National";
    public const string Baccalaureate = "The Egyptian Baccalaureate";

    public const string BritishKey = "IG";
    public const string British = "British (IGCSE)";

    // Old profile rows and in-flight requests may still carry the original game label.
    public static string? CurrentLabel(string? value) => value switch
    {
        PreviousNational => National,
        BritishKey => British,
        _ => value
    };

    public static string? StoredCurriculum(string? value) => value == British ? BritishKey : value;

    public static string DisplayName(int grade) => grade == 11 ? Baccalaureate : National;
}
