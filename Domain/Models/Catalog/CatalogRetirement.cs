namespace Domain.Models.Catalog;

public sealed class CatalogRetirement
{
    public Guid QuestionId { get; set; }
    public Guid ContextId { get; set; }
    public Guid PublicationId { get; set; }
    public DateTime RetiredAtUtc { get; set; }
}
