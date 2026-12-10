using System.Threading.RateLimiting;
using Company.Shared;
using IdentityHost;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders().AddConsole();
if (!builder.Environment.IsDevelopment())
    throw new InvalidOperationException("This local assessment identity service requires Development. Configure production identity as described in docs/SECURITY.md.");

builder.Services.AddSingleton(new Brand("Meridian", "Identity", "M", "identity", "Atlas", "http://localhost:5101", "meridian-identity", ".Meridian.Identity"));
builder.Services.AddRazorPages();
builder.Services.AddControllers();
var dataDirectory = builder.Configuration["DataDirectory"] ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataDirectory);
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "keys")))
    .SetApplicationName("meridian-identity");
builder.Services.AddDbContext<IdentityDatabase>(options =>
{
    options.UseSqlite($"Data Source={Path.Combine(dataDirectory, "identity.db")}");
    options.UseOpenIddict();
});
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
}).AddEntityFrameworkStores<IdentityDatabase>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = ".Meridian.Identity";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.LoginPath = "/Login";
    options.ExpireTimeSpan = TimeSpan.FromHours(4);
    options.SlidingExpiration = false;
});
builder.Services.AddOpenIddict()
    .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<IdentityDatabase>())
    .AddServer(options =>
    {
        options.SetIssuer(new Uri("http://localhost:5100/"));
        options.SetAuthorizationEndpointUris("/connect/authorize");
        options.SetTokenEndpointUris("/connect/token");
        options.SetEndSessionEndpointUris("/connect/endsession");
        options.AllowAuthorizationCodeFlow();
        options.RequireProofKeyForCodeExchange();
        options.RegisterScopes(Scopes.Profile, Scopes.Email);
        options.SetAuthorizationCodeLifetime(TimeSpan.FromMinutes(1));
        options.SetAccessTokenLifetime(TimeSpan.FromMinutes(5));
        options.SetIdentityTokenLifetime(TimeSpan.FromMinutes(5));
        // Isolated demo keys; in production use managed, persistent signing certificates.
        options.AddEphemeralEncryptionKey().AddEphemeralSigningKey();
        options.UseAspNetCore().EnableAuthorizationEndpointPassthrough()
            .EnableTokenEndpointPassthrough().EnableEndSessionEndpointPassthrough()
            .DisableTransportSecurityRequirement(); // Loopback Development only.
    });
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => HttpMethods.IsPost(context.Request.Method)
        ? RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
            { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })
        : RateLimitPartition.GetNoLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown"));
});

var app = builder.Build();
app.UseExceptionHandler("/Error");
app.UseStatusCodePages(async status =>
{
    // A stale/missing anti-forgery cookie must fail closed, but offer a fresh flow.
    var context = status.HttpContext;
    if (context.Response.StatusCode == 400 && context.Request.Path.Equals("/Login", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>Restart sign-in · Meridian</title><link rel=\"stylesheet\" href=\"/_content/Company.Shared/site.css\"></head><body class=\"identity\"><main class=\"identity-home\"><section class=\"card\"><div class=\"eyebrow\">MERIDIAN IDENTITY</div><h1>Let’s restart your sign-in.</h1><p>This login page has expired or belongs to another browser session. Start from your app in this browser to get a fresh, protected login.</p><a class=\"button primary\" href=\"http://localhost:5101/account/login\">Continue to Atlas</a> <a class=\"button secondary\" href=\"http://localhost:5102/account/login\">Continue to Beacon</a></section></main></body></html>");
    }
});
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers.ContentSecurityPolicy = "default-src 'self'; style-src 'self'; img-src 'self' data:; form-action 'self' http://localhost:5101 http://localhost:5102; frame-ancestors 'none'; base-uri 'self'";
    await next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapRazorPages();
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
await SeedData.InitializeAsync(app.Services, builder.Configuration);
await app.RunAsync();
