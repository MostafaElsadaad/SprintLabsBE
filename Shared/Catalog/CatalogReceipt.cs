namespace Shared.Catalog;

public sealed record CatalogReceipt
{
    public Guid PublicationId { get; init; }
    public string Environment { get; init; } = "";
    public Guid ContextId { get; init; }
    public string ManifestSha256 { get; init; } = "";
    public string Status { get; init; } = "staging";
    public long Generation { get; init; }
    public List<CatalogQuestionReceipt> Questions { get; init; } = new();
    public int ReceivedQuestions { get; init; }
    public int ReceivedAssets { get; init; }
}
