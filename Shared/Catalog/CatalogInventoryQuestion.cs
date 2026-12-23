namespace Shared.Catalog;

public sealed record CatalogInventoryQuestion(Guid QuestionId, string SourceJson, string SourceSha256);
