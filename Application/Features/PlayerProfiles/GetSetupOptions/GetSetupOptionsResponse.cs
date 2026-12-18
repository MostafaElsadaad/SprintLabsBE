namespace Application.Features.PlayerProfiles.GetSetupOptions;

public class GetSetupOptionsResponse
{
    public int[] Grades { get; set; } = [];
    public string[] Genders { get; set; } = ["male", "female"];
    public List<EducationOptionDto> EducationOptions { get; set; } = new();
}
