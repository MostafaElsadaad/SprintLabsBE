namespace Shared.Catalog;

public sealed record CatalogContextReceipt(Guid ContextId, string Environment, long Generation, List<Guid> ActiveQuestionIds);
