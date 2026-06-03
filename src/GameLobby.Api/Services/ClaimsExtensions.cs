using System.Security.Claims;

namespace GameLobby.Api.Services;

public static class ClaimsExtensions
{
    public static Guid GetPlayerId(this ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier)
                 ?? throw new UnauthorizedAccessException("Missing player id claim.");
        return Guid.Parse(id);
    }

    public static string GetUsername(this ClaimsPrincipal user)
        => user.FindFirstValue(ClaimTypes.Name) ?? "unknown";
}
