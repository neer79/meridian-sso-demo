using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Company.Shared;

public static class SsoExtensions
{
    public static void AddCompanySso(this WebApplicationBuilder builder, Brand brand)
    {
        builder.Logging.ClearProviders().AddConsole();
        // Explicitly a loopback demo. Never silently fall back to demo secrets in production.
        if (!builder.Environment.IsDevelopment())
            throw new InvalidOperationException("This assessment demo must run in Development. See docs/SECURITY.md before production deployment.");

        builder.Services.AddSingleton(brand);
        builder.Services.AddRazorPages();
        builder.Services.AddControllers().AddApplicationPart(typeof(AccountController).Assembly);
        var keys = Path.Combine(builder.Configuration["DataDirectory"] ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data"), "keys");
        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keys))
            .SetApplicationName(brand.ClientId);
        builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
        })
        .AddCookie(options =>
        {
            options.Cookie.Name = brand.CookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            options.SlidingExpiration = false;
            options.Events.OnRedirectToLogin = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api")) context.Response.StatusCode = 401;
                else context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
        })
        .AddOpenIdConnect(options =>
        {
            options.Authority = "http://localhost:5100/";
            options.RequireHttpsMetadata = false; // Development loopback only.
            options.ClientId = brand.ClientId;
            options.ClientSecret = builder.Configuration["Sso:ClientSecret"]
                ?? $"{brand.ClientId}-local-demo-secret-change-before-deployment";
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.ResponseMode = OpenIdConnectResponseMode.Query;
            options.UsePkce = true;
            options.MapInboundClaims = false;
            options.SaveTokens = false; // No downstream API access; discard tokens after validation.
            options.GetClaimsFromUserInfoEndpoint = false;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.Scope.Add("email");
            options.TokenValidationParameters.NameClaimType = "name";
            options.TokenValidationParameters.RoleClaimType = "role";
            options.TokenValidationParameters.ValidateIssuer = true;
            options.TokenValidationParameters.ValidateAudience = true;
            options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
            // Query callbacks allow Lax cookies on local HTTP. Production requires HTTPS/Secure.
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.NonceCookie.SameSite = SameSiteMode.Lax;
            options.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.Events.OnRedirectToIdentityProviderForSignOut = context =>
            {
                context.ProtocolMessage.ClientId = brand.ClientId;
                return Task.CompletedTask;
            };
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                context.Response.Redirect("/Login?error=signin");
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToIdentityProvider = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api"))
                {
                    context.Response.StatusCode = 401;
                    context.HandleResponse();
                }
                return Task.CompletedTask;
            };
        });
        builder.Services.AddAuthorization();
    }

    public static void UseCompanySso(this WebApplication app)
    {
        app.UseExceptionHandler("/Error");
        app.Use(async (context, next) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            context.Response.Headers.ContentSecurityPolicy = "default-src 'self'; style-src 'self'; img-src 'self' data:; form-action 'self' http://localhost:5100; frame-ancestors 'none'; base-uri 'self'";
            await next();
        });
        app.UseStaticFiles();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapRazorPages();
        app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
        app.MapGet("/api/me", (ClaimsPrincipal user) => Results.Ok(new
        {
            issuer = "http://localhost:5100/", subject = user.FindFirstValue("sub"),
            name = user.Identity?.Name, email = user.FindFirstValue("email"), client = app.Services.GetRequiredService<Brand>().ClientId
        })).RequireAuthorization();
    }

    public static string Subject(this ClaimsPrincipal user) =>
        user.FindFirstValue("sub") ?? throw new InvalidOperationException("Validated identity is missing sub.");
}
