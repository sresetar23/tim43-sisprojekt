using System.Security.Claims;

namespace EvidencePortal.Api.Services.Auth;

public class CurrentCompany(IHttpContextAccessor accessor)
{
    public const string OibClaim = "oib";

    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public int? Id =>
        User?.Identity?.IsAuthenticated == true
        && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : null;

    public int RequiredId => Id ?? throw new InvalidOperationException("No company is signed in.");

    public string? Name => User?.FindFirstValue(ClaimTypes.Name);

    public string? Oib => User?.FindFirstValue(OibClaim);
}
