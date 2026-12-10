using Company.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityHost;

public static class SeedData
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<IdentityDatabase>();
        await database.Database.EnsureCreatedAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (var (id, email, name) in new[]
        {
            (DemoUsers.AliceId, "alice@meridian.example", "Alice Morgan"),
            (DemoUsers.BobId, "bob@meridian.example", "Bob Patel")
        })
        {
            if (await users.FindByIdAsync(id) is not null) continue;
            var result = await users.CreateAsync(new ApplicationUser
            {
                Id = id, UserName = email, Email = email, EmailConfirmed = true,
                DisplayName = name, LockoutEnabled = true
            }, DemoUsers.Password);
            if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        var clients = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        foreach (var (id, port, name) in new[] { ("atlas", 5101, "Atlas Projects"), ("beacon", 5102, "Beacon Benefits") })
        {
            var descriptor = new OpenIddictApplicationDescriptor
            {
                ClientId = id, ClientSecret = configuration[$"Clients:{id}:Secret"] ?? $"{id}-local-demo-secret-change-before-deployment",
                ClientType = ClientTypes.Confidential, ConsentType = ConsentTypes.Implicit,
                DisplayName = name,
                RedirectUris = { new Uri($"http://localhost:{port}/signin-oidc") },
                PostLogoutRedirectUris = { new Uri($"http://localhost:{port}/signout-callback-oidc") },
                Permissions =
                {
                    Permissions.Endpoints.Authorization, Permissions.Endpoints.Token, Permissions.Endpoints.EndSession,
                    Permissions.GrantTypes.AuthorizationCode, Permissions.ResponseTypes.Code,
                    Permissions.Scopes.Profile, Permissions.Scopes.Email
                },
                Requirements = { Requirements.Features.ProofKeyForCodeExchange }
            };
            var existing = await clients.FindByClientIdAsync(id);
            if (existing is null) await clients.CreateAsync(descriptor);
            else await clients.UpdateAsync(existing, descriptor);
        }
    }
}
