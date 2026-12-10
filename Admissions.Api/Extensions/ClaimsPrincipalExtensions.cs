using System.Security.Claims;
using Admissions.Application.Common;
using Admissions.Domain.Enums;

namespace Admissions.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        if (!Guid.TryParse(raw, out var id))
            throw new ApiException(401, "Недействительный токен авторизации.", "unauthorized");
        return id;
    }

    public static UserRole GetUserRole(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.Role);
        if (!Enum.TryParse<UserRole>(raw, true, out var role))
            throw new ApiException(403, "Роль пользователя не определена.", "forbidden");
        return role;
    }
}
