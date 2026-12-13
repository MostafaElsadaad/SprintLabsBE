namespace Domain.Models.Catalog;

public sealed class CatalogContext
{
    public Guid ContextId { get; set; }
    public long Generation { get; set; }
}
