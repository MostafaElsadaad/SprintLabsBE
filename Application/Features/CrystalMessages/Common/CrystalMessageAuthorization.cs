using System.Net;
using Domain.Services;
using Shared.Enums;
using Shared.Exceptions;

namespace Application.Features.CrystalMessages.Common;

internal static class CrystalMessageAuthorization
{
    internal static async Task RequirePlatformAdmin(IUserService users, long userId)
    {
        var user = await users.GetCurrentUser(userId);
        if (user == null || !user.IsPlatformAdmin || user.IsSuspended || user.IsLockedOut || user.Status != "Active")
            throw new GenericException(ErrorCode.Failure, ErrorMessage.InvalidAccessToken, HttpStatusCode.Forbidden);
    }
}
