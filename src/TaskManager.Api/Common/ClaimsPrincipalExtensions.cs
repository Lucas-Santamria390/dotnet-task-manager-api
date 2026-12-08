using System.Security.Claims;

namespace TaskManager.Api.Common;

public static class ClaimsPrincipalExtensions
{
    /// <summary>Returns the authenticated user id from the token claims.</summary>
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        string? value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(value, out Guid userId))
        {
            throw new UnauthorizedAccessException("The authenticated principal has no valid user identifier.");
        }

        return userId;
    }
}
