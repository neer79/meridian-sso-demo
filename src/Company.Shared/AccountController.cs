using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Company.Shared;

[Route("account")]
public sealed class AccountController : Controller
{
    [HttpGet("login")]
    public IActionResult Login() => Challenge(new AuthenticationProperties { RedirectUri = "/" }, OpenIdConnectDefaults.AuthenticationScheme);

    [Authorize, HttpPost("logout"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return LocalRedirect("/Login?signedOut=true");
    }

    [Authorize, HttpPost("end-sso"), ValidateAntiForgeryToken]
    public IActionResult EndSso() => SignOut(new AuthenticationProperties { RedirectUri = "/Login?ssoEnded=true" },
        CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme);
}
