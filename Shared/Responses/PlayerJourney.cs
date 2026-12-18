namespace Shared.Responses;

public sealed record PlayerJourney(string Curriculum, int Grade, string Subject, int Unit, string Language)
{
    public const string National = "Egyptian National Curriculum";
    public const string NationalKey = "Eg National";
    public const string Baccalaureate = "The Egyptian Baccalaureate";

    public static string DisplayName(int grade) => grade == 11 ? Baccalaureate : National;
}
