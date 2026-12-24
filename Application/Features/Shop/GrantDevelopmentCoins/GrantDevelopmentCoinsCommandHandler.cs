using System.Net;
using Domain.Services;
using MediatR;
using Microsoft.Extensions.Options;
using Shared.Enums;
using Shared.Exceptions;
using Shared.Options;
using Shared.Responses.Shop;

namespace Application.Features.Shop.GrantDevelopmentCoins;

public sealed class GrantDevelopmentCoinsCommandHandler(IShopService shop, IDevelopmentAuthenticationGuard guard,
    IOptions<DevelopmentAuthenticationOptions> options)
    : IRequestHandler<GrantDevelopmentCoinsCommand, DevelopmentCoinReceipt>
{
    public Task<DevelopmentCoinReceipt> Handle(GrantDevelopmentCoinsCommand request, CancellationToken ct)
    {
        if (!options.Value.EnableCoinGrants || string.IsNullOrWhiteSpace(options.Value.ApiKey))
            throw new GenericException(ErrorCode.Failure, ErrorMessage.NotFound, HttpStatusCode.NotFound);

        guard.EnsureEndpointAccess(request.SuppliedApiKeys);
        return shop.GrantDevelopmentCoinsAsync(request.UserId, request.RequestId, ct);
    }
}
