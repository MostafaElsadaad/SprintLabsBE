namespace Shared.Catalog;

public sealed record CatalogInventoryRequest { public string Environment { get; init; } = ""; public List<CatalogInventoryQuestion> Questions { get; init; } = new(); }
