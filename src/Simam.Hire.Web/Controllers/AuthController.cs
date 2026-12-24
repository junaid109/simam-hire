// Built by Junaid Malik · Simam Digital
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Simam.Hire.Domain.Operations;
using Simam.Hire.Web.Features.Portal;
using Simam.Hire.Web.Infrastructure;

namespace Simam.Hire.Web.Controllers;

public sealed record SignInViewModel(bool DemoSignIn, IReadOnlyList<Persona> Personas, string? ReturnUrl);

/// <summary>
/// Sign-in. Locally (<c>Auth:DemoSignIn=true</c>, Development only by default) you pick one of the seeded demo accounts,
/// so there are no passwords in the repository. A real deployment plugs in an OpenID Connect provider instead
/// (docs/adr/0003-demo-sign-in.md).
/// </summary>
public sealed class AuthController(PortalService portal, IConfiguration configuration) : Controller
{
    private bool DemoSignIn => configuration.GetValue("Auth:DemoSignIn", false);

    [HttpGet("sign-in")]
    public async Task<IActionResult> SignIn(string? returnUrl, CancellationToken ct) =>
        View(new SignInViewModel(DemoSignIn, DemoSignIn ? await portal.PersonasAsync(ct) : [], returnUrl));

    [HttpPost("sign-in")]
    public async Task<IActionResult> SignIn(int userId, string? returnUrl, CancellationToken ct)
    {
        if (!DemoSignIn)
        {
            return NotFound();
        }

        var user = await portal.SignInAsync(userId, ct);
        if (user is null)
        {
            TempData.Error("That account is not active.");
            return RedirectToAction(nameof(SignIn), new { returnUrl });
        }

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, HireClaims.For(user));
        Response.Cookies.Delete(HireClaims.OfficeDepotCookie);
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return user.Role switch
        {
            Roles.Customer => RedirectToAction("Index", "Account"),
            Roles.Administrator => RedirectToAction("Index", "Dashboard", new { area = "System" }),
            _ => RedirectToAction("Index", "Dashboard", new { area = "Office" }),
        };
    }

    [HttpPost("sign-out")]
    public new async Task<IActionResult> SignOut()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet("access-denied")]
    public IActionResult AccessDenied() => View();
}
