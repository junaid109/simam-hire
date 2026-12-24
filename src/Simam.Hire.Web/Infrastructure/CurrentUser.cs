// Built by Junaid Malik · Simam Digital
using System.Globalization;
using System.Security.Claims;
using Simam.Hire.Domain.Operations;

namespace Simam.Hire.Web.Infrastructure;

/// <summary>The signed-in person, read from their cookie claims.</summary>
public interface ICurrentUser
{
    bool IsSignedIn { get; }

    int? UserId { get; }

    string Name { get; }

    string? Role { get; }

    int? DepotId { get; }

    int? CustomerId { get; }

    bool IsStaff { get; }

    bool IsManager { get; }

    bool IsAdministrator { get; }

    /// <summary>The depot the back office is filtered to (null = all depots). Defaults to the user's own depot.</summary>
    int? OfficeDepotId { get; }
}

public static class HireClaims
{
    public const string DepotId = "hire:depot";
    public const string CustomerId = "hire:customer";
    public const string OfficeDepotCookie = "hire-office-depot";

    public static ClaimsPrincipal For(AppUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
        };
        if (user.DepotId is { } depot)
        {
            claims.Add(new Claim(DepotId, depot.ToString(CultureInfo.InvariantCulture)));
        }

        if (user.CustomerId is { } customer)
        {
            claims.Add(new Claim(CustomerId, customer.ToString(CultureInfo.InvariantCulture)));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "simam-hire"));
    }
}

internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsSignedIn => Principal?.Identity?.IsAuthenticated == true;

    public int? UserId => Int(ClaimTypes.NameIdentifier);

    public string Name => Principal?.Identity?.Name ?? "System";

    public string? Role => Principal?.FindFirstValue(ClaimTypes.Role);

    public int? DepotId => Int(HireClaims.DepotId);

    public int? CustomerId => Int(HireClaims.CustomerId);

    public bool IsStaff => Role is Roles.Counter or Roles.DepotManager or Roles.Administrator;

    public bool IsManager => Role is Roles.DepotManager or Roles.Administrator;

    public bool IsAdministrator => Role == Roles.Administrator;

    public int? OfficeDepotId
    {
        get
        {
            var cookie = accessor.HttpContext?.Request.Cookies[HireClaims.OfficeDepotCookie];
            if (cookie == "all")
            {
                return null;
            }

            return int.TryParse(cookie, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : DepotId;
        }
    }

    private int? Int(string type) =>
        int.TryParse(Principal?.FindFirstValue(type), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
}
