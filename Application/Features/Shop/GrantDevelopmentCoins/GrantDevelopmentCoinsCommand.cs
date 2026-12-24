using MediatR;
using Shared.Responses.Shop;

namespace Application.Features.Shop.GrantDevelopmentCoins;

public sealed class GrantDevelopmentCoinsCommand : IRequest<DevelopmentCoinReceipt>
{
    public long UserId { get; init; }
    public Guid RequestId { get; init; }
    public IReadOnlyCollection<string> SuppliedApiKeys { get; init; } = [];
}
