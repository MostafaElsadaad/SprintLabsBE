namespace Domain.Models.Catalog;

public sealed class CatalogQuestion
{
    public Guid QuestionId { get; set; }
    public Guid ContextId { get; set; }
    public string SourceJson { get; set; } = ""; public string SourceSha256 { get; set; } = ""; public bool Active { get; set; }
}
