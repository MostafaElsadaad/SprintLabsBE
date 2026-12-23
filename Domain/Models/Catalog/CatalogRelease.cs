namespace Domain.Models.Catalog;

public sealed class CatalogRelease
{
    public Guid PublicationId { get; set; }
    public Guid ContextId { get; set; }
    public string Environment { get; set; } = "";
    public string ManifestJson { get; set; } = ""; public string ManifestSha256 { get; set; } = "";
    public string Status { get; set; } = "staging"; public long Generation { get; set; }
    public string? DataReceiptJson { get; set; }
}
