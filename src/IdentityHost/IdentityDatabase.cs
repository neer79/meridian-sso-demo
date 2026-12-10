using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace IdentityHost;

public sealed class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = "";
}

public sealed class IdentityDatabase(DbContextOptions<IdentityDatabase> options)
    : IdentityDbContext<ApplicationUser>(options);
