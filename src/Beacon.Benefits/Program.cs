using Beacon.Benefits;
using Company.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddCompanySso(new Brand("Beacon", "Benefits", "B", "beacon", "Atlas", "http://localhost:5101", "beacon", ".Beacon.Session"));
var data = builder.Configuration["DataDirectory"] ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(data);
builder.Services.AddDbContext<BenefitsDatabase>(options => options.UseSqlite($"Data Source={Path.Combine(data, "beacon.db")}"));
var app = builder.Build();
app.UseCompanySso();
app.MapGet("/api/claims", async (System.Security.Claims.ClaimsPrincipal user, BenefitsDatabase db) =>
    await db.Claims.Where(c => c.OwnerSubject == user.Subject()).Select(c => new { c.Id, c.Description, c.Category, c.Amount, c.Status }).ToListAsync()).RequireAuthorization();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BenefitsDatabase>();
    await db.Database.EnsureCreatedAsync();
    if (!await db.Claims.AnyAsync())
    {
        db.Claims.AddRange(
            new BenefitClaim { OwnerSubject = DemoUsers.AliceId, Description = "Annual eye examination", Category = "Wellness", Amount = 85, Status = "Approved" },
            new BenefitClaim { OwnerSubject = DemoUsers.AliceId, Description = "Professional development course", Category = "Learning", Amount = 240, Status = "Pending" },
            new BenefitClaim { OwnerSubject = DemoUsers.BobId, Description = "Bob's gym membership", Category = "Wellness", Amount = 65, Status = "Pending" });
        await db.SaveChangesAsync();
    }
}
await app.RunAsync();
