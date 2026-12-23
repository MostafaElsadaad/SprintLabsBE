namespace Shared.Options;

public sealed class CatalogPublicationOptions
{
    public const string SectionName = "CatalogPublication";
    public bool Enabled { get; set; }
    public string EnvironmentName { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string DataBaseUrl { get; set; } = "";
    public string DataApiKey { get; set; } = "";
    public bool EnforcePublishedQuestions { get; set; }
    public string PublicAssetBaseUrl { get; set; } = "";
}
