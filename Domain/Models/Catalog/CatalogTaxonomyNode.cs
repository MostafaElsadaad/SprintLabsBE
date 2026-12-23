namespace Domain.Models.Catalog;

public sealed class CatalogTaxonomyNode
{
    public string Kind { get; set; } = "";
    public Guid Id { get; set; }
    public Guid ContextId { get; set; }
    public Guid ParentId { get; set; }
    public long Number { get; set; }
    public string IdentityJson { get; set; } = "";
    public string Description { get; set; } = "";
}
