namespace Application.Features.PlayerProfiles.GetSetupOptions;

public class EducationOptionDto
{
    public string Curriculum { get; set; } = string.Empty;
    internal int[] Grades { get; set; } = [];
    public string Language { get; set; } = string.Empty;
}
