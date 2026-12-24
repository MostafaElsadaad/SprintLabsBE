namespace Shared.Responses.Shop;

public sealed record DevelopmentCoinReceipt(Guid RequestId, int CoinsGranted, int CoinsAfter);
