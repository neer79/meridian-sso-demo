using Atlas.Projects;
using Company.Shared;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddCompanySso(new Brand("Atlas", "Projects", "A", "atlas", "Beacon", "http://localhost:5102", "atlas", ".Atlas.Session"));
var data = builder.Configuration["DataDirectory"] ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(data);
builder.Services.AddDbContext<ProjectsDatabase>(options => options.UseSqlite($"Data Source={Path.Combine(data, "atlas.db")}"));
var app = builder.Build();
app.UseCompanySso();
app.MapGet("/api/projects", async (System.Security.Claims.ClaimsPrincipal user, ProjectsDatabase db) =>
    await db.Projects.Where(p => p.OwnerSubject == user.Subject()).Select(p => new { p.Id, p.Title, p.Status, p.DueDate }).ToListAsync()).RequireAuthorization();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ProjectsDatabase>();
    await db.Database.EnsureCreatedAsync();
    if (!await db.Projects.AnyAsync())
    {
        db.Projects.AddRange(
            new Project { OwnerSubject = DemoUsers.AliceId, Title = "Customer portal refresh", Status = "In progress", DueDate = new DateOnly(2026, 12, 18) },
            new Project { OwnerSubject = DemoUsers.AliceId, Title = "Quarterly delivery review", Status = "Planning", DueDate = new DateOnly(2026, 12, 22) },
            new Project { OwnerSubject = DemoUsers.AliceId, Title = "Accessibility audit", Status = "Complete", DueDate = new DateOnly(2026, 12, 9) },
            new Project { OwnerSubject = DemoUsers.BobId, Title = "Bob's operations roadmap", Status = "Planning", DueDate = new DateOnly(2026, 12, 28) });
        await db.SaveChangesAsync();
    }
}
await app.RunAsync();
