namespace Domain.Models;

public sealed class CrystalMessage
{
    public long Id { get; set; }
    public string EventKey { get; set; } = string.Empty;
    public string EnglishText { get; set; } = string.Empty;
    public string ArabicText { get; set; } = string.Empty;
}
