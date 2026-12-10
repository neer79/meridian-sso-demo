using System.Security.Claims;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityHost.Controllers;

public sealed class AuthorizationController(UserManager<ApplicationUser> users) : Controller
{
    [HttpGet("~/connect/authorize")]
    public async Task<IActionResult> AuthorizeRequest()
    {
        // OpenIddict validates the client, exact redirect URI, scopes and PKCE before this runs.
        var request = HttpContext.GetOpenIddictServerRequest()!;
        var session = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        if (!session.Succeeded)
        {
            if (request.HasPromptValue(PromptValues.None))
                return ProtocolError(Errors.LoginRequired, "Sign in is required.");
            return Challenge(new AuthenticationProperties { RedirectUri = Request.Path + Request.QueryString }, IdentityConstants.ApplicationScheme);
        }

        var user = await users.GetUserAsync(session.Principal!);
        if (user is null || await users.IsLockedOutAsync(user))
            return ProtocolError(Errors.AccessDenied, "This account is unavailable.");

        var identity = new ClaimsIdentity(TokenValidationParameters.DefaultAuthenticationType, Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Subject, user.Id)
            .SetClaim(Claims.Name, user.DisplayName)
            .SetClaim(Claims.Email, user.Email);
        var principal = new ClaimsPrincipal(identity);
        principal.SetScopes(request.GetScopes());
        // Both first-party clients use a common subject; business data never enters tokens.
        principal.SetDestinations(claim => claim.Type switch
        {
            Claims.Name when principal.HasScope(Scopes.Profile) => [Destinations.IdentityToken],
            Claims.Email when principal.HasScope(Scopes.Email) => [Destinations.IdentityToken],
            _ => []
        });
        return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    [HttpPost("~/connect/token"), IgnoreAntiforgeryToken]
    public async Task<IActionResult> Exchange()
    {
        // This is a back-channel endpoint protected by client authentication and PKCE, not cookies.
        var request = HttpContext.GetOpenIddictServerRequest()!;
        if (!request.IsAuthorizationCodeGrantType()) return BadRequest();
        var ticket = await HttpContext.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        if (!ticket.Succeeded || ticket.Principal is null)
            return ProtocolError(Errors.InvalidGrant, "The authorization code is invalid.");
        var user = await users.FindByIdAsync(ticket.Principal.GetClaim(Claims.Subject)!);
        if (user is null || await users.IsLockedOutAsync(user))
            return ProtocolError(Errors.InvalidGrant, "This account is unavailable.");
        return SignIn(ticket.Principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private ForbidResult ProtocolError(string error, string description) => Forbid(
        new AuthenticationProperties(new Dictionary<string, string?>
        {
            [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description
        }), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
}
