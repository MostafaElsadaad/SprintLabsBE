using MediatR;
namespace Application.Features.PlayerProfiles.GetSetupOptions;

public class GetSetupOptionsQuery : IRequest<GetSetupOptionsResponse> {
    public long UserId { get; init; }
}
