namespace Shared.Catalog;

public sealed record CatalogInventoryItem(Guid QuestionId, string Status, string? Reason = null);
